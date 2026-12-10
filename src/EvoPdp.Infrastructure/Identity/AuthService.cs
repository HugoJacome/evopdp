using System.Data.Common;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using EvoPdp.Application.Abstractions;
using EvoPdp.Domain.Audit;
using EvoPdp.Domain.Common;
using EvoPdp.Domain.Identity;
using EvoPdp.Infrastructure.Persistence;
using EvoPdp.Shared;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EvoPdp.Infrastructure.Identity;

public sealed record LoginOutcome(string Status, ClaimsPrincipal? Principal, string? AuthScheme);

/// <summary>Password + TOTP login with per-tenant lockout (AC-ID-01..05).</summary>
public sealed class AuthService(
    AppDbContext db,
    UserManager<AppUser> users,
    ITenantContext tenant,
    IRequestInfo request,
    IAuditTrail audit,
    TimeProvider clock)
{
    public const int RecoveryCodeCount = 10;

    public async Task<Result<LoginOutcome>> LoginAsync(LoginRequest login, CancellationToken ct)
    {
        var user = await FindUserAsync(login.Email, ct);
        if (user is null)
        {
            return Result<LoginOutcome>.Fail(Errors.InvalidCredentials);
        }

        var settings = await db.TenantSettings.AsNoTracking().SingleAsync(ct);
        var now = clock.GetUtcNow();
        if (user.LockoutEnd is { } end && end > now)
        {
            audit.Record(Modules.Users, AuditActions.LoginLockedOut, nameof(AppUser), user.Id.ToString());
            await db.SaveChangesAsync(ct);
            return Result<LoginOutcome>.Fail(Errors.LockedOut);
        }

        if (user.Status != "active" || !await users.CheckPasswordAsync(user, login.Password))
        {
            return Result<LoginOutcome>.Fail(await RegisterFailureAsync(user, settings.LockoutAttempts, settings.LockoutMinutes, ct));
        }

        user.AccessFailedCount = 0;
        if (user.TwoFactorEnabled)
        {
            await db.SaveChangesAsync(ct);
            var pending = new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()), new Claim(AuthClaims.TenantId, user.TenantId.ToString())],
                AuthClaims.PendingScheme);
            return Result<LoginOutcome>.Ok(new LoginOutcome("2fa_required", new ClaimsPrincipal(pending), AuthClaims.PendingScheme));
        }

        var principal = await OpenSessionAsync(user, mfa: false, ct);
        var status = await RequiresTwoFactorAsync(user.Id, ct) ? "2fa_setup_required" : "ok";
        return Result<LoginOutcome>.Ok(new LoginOutcome(status, principal, AuthClaims.AuthScheme));
    }

    public async Task<Result<ClaimsPrincipal>> CompleteTwoFactorAsync(Guid userId, TwoFactorRequest input, CancellationToken ct)
    {
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null)
        {
            return Result<ClaimsPrincipal>.Fail(Errors.InvalidCredentials);
        }

        var settings = await db.TenantSettings.AsNoTracking().SingleAsync(ct);
        if (user.LockoutEnd is { } end && end > clock.GetUtcNow())
        {
            return Result<ClaimsPrincipal>.Fail(Errors.LockedOut);
        }

        var code = input.Code.Replace(" ", string.Empty, StringComparison.Ordinal).Replace("-", string.Empty, StringComparison.Ordinal);
        var valid = input.IsRecoveryCode
            ? await RedeemRecoveryCodeAsync(user, code, ct)
            : await users.VerifyTwoFactorTokenAsync(user, TokenOptions.DefaultAuthenticatorProvider, code);
        if (!valid)
        {
            var error = await RegisterFailureAsync(user, settings.LockoutAttempts, settings.LockoutMinutes, ct);
            return Result<ClaimsPrincipal>.Fail(error == Errors.LockedOut ? error : Errors.InvalidCode);
        }

        user.AccessFailedCount = 0;
        return Result<ClaimsPrincipal>.Ok(await OpenSessionAsync(user, mfa: true, ct));
    }

    public async Task<TwoFactorSetupDto> BeginTwoFactorSetupAsync(Guid userId, CancellationToken ct)
    {
        var user = await db.Users.SingleAsync(u => u.Id == userId, ct);
        var key = await users.GetAuthenticatorKeyAsync(user);
        if (string.IsNullOrEmpty(key))
        {
            await users.ResetAuthenticatorKeyAsync(user);
            key = await users.GetAuthenticatorKeyAsync(user) ?? string.Empty;
        }

        var label = Uri.EscapeDataString($"EvoPDP:{user.Email}");
        var uri = $"otpauth://totp/{label}?secret={key}&issuer=EvoPDP&digits=6";
        return new TwoFactorSetupDto(FormatKey(key), uri);
    }

    public async Task<Result<(ClaimsPrincipal Principal, IReadOnlyList<string> Codes)>> EnableTwoFactorAsync(Guid userId, Guid sessionId, string code, CancellationToken ct)
    {
        var user = await db.Users.SingleAsync(u => u.Id == userId, ct);
        if (!await users.VerifyTwoFactorTokenAsync(user, TokenOptions.DefaultAuthenticatorProvider, code.Replace(" ", string.Empty, StringComparison.Ordinal)))
        {
            return Result<(ClaimsPrincipal, IReadOnlyList<string>)>.Fail(Errors.InvalidCode);
        }

        await users.SetTwoFactorEnabledAsync(user, true);
        var codes = await ReplaceRecoveryCodesAsync(user, ct);
        audit.Record(Modules.Users, AuditActions.TwoFactorEnabled, nameof(AppUser), user.Id.ToString());
        var session = await db.Sessions.SingleAsync(s => s.Id == sessionId, ct);
        await db.SaveChangesAsync(ct);
        return Result<(ClaimsPrincipal, IReadOnlyList<string>)>.Ok((BuildPrincipal(user, session.Id, mfa: true), codes));
    }

    public async Task LogoutAsync(Guid sessionId, CancellationToken ct)
    {
        var session = await db.Sessions.SingleOrDefaultAsync(s => s.Id == sessionId, ct);
        if (session is null)
        {
            return;
        }

        session.RevokedAtUtc = clock.GetUtcNow().UtcDateTime;
        audit.Record(Modules.Users, AuditActions.Logout, nameof(AppUser), session.UserId.ToString());
        await db.SaveChangesAsync(ct);
    }

    public Task<bool> RequiresTwoFactorAsync(Guid userId, CancellationToken ct) =>
        db.UserRoles.AnyAsync(ur => ur.UserId == userId && ur.Role!.RequiresTwoFactor, ct);

    internal static byte[] HashCode(string code) => SHA256.HashData(Encoding.UTF8.GetBytes(code.ToUpperInvariant()));

    private async Task<AppUser?> FindUserAsync(string email, CancellationToken ct)
    {
        var normalized = users.NormalizeEmail(email);
        if (string.IsNullOrEmpty(normalized))
        {
            return null;
        }

        // auth_tenant_for_email is SECURITY DEFINER: the only lookup that crosses tenants, and it returns just the tenant id.
        var conn = db.Database.GetDbConnection();
        await db.Database.OpenConnectionAsync(ct);
        Guid? tenantId;
        try
        {
            await using DbCommand cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT auth_tenant_for_email(@e)";
            var p = cmd.CreateParameter();
            p.ParameterName = "e";
            p.Value = normalized;
            cmd.Parameters.Add(p);
            tenantId = await cmd.ExecuteScalarAsync(ct) as Guid?;
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }

        if (tenantId is not { } tid)
        {
            return null;
        }

        tenant.Set(tid, null);
        return await db.Users.SingleOrDefaultAsync(u => u.NormalizedEmail == normalized, ct);
    }

    private async Task<string> RegisterFailureAsync(AppUser user, int maxAttempts, int lockoutMinutes, CancellationToken ct)
    {
        user.AccessFailedCount++;
        string error = Errors.InvalidCredentials;
        if (user.AccessFailedCount >= maxAttempts)
        {
            user.LockoutEnd = clock.GetUtcNow().AddMinutes(lockoutMinutes);
            user.AccessFailedCount = 0;
            audit.Record(Modules.Users, AuditActions.LoginLockedOut, nameof(AppUser), user.Id.ToString(), data: new { minutes = lockoutMinutes });
            error = Errors.LockedOut;
        }
        else
        {
            audit.Record(Modules.Users, AuditActions.LoginFailed, nameof(AppUser), user.Id.ToString(), data: new { attempt = user.AccessFailedCount });
        }

        await db.SaveChangesAsync(ct);
        return error;
    }

    private async Task<ClaimsPrincipal> OpenSessionAsync(AppUser user, bool mfa, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        tenant.Set(user.TenantId, user.Id);
        var session = new UserSession
        {
            TenantId = user.TenantId,
            UserId = user.Id,
            CreatedAtUtc = now,
            LastSeenAtUtc = now,
            Ip = request.Ip,
            UserAgent = request.UserAgent is { Length: > 300 } ua ? ua[..300] : request.UserAgent,
        };
        db.Sessions.Add(session);
        user.LastLoginAtUtc = now;
        user.LastLoginIp = request.Ip;
        audit.Record(Modules.Users, AuditActions.Login, nameof(AppUser), user.Id.ToString(), data: new { mfa });
        await db.SaveChangesAsync(ct);
        return BuildPrincipal(user, session.Id, mfa);
    }

    private static ClaimsPrincipal BuildPrincipal(AppUser user, Guid sessionId, bool mfa)
    {
        var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.FullName),
                new Claim(AuthClaims.TenantId, user.TenantId.ToString()),
                new Claim(AuthClaims.SessionId, sessionId.ToString()),
                new Claim(AuthClaims.Mfa, mfa ? "1" : "0"),
            ],
            AuthClaims.AuthScheme);
        return new ClaimsPrincipal(identity);
    }

    private async Task<bool> RedeemRecoveryCodeAsync(AppUser user, string code, CancellationToken ct)
    {
        var hash = HashCode(code);
        var codes = await db.RecoveryCodes.Where(r => r.UserId == user.Id && r.UsedAtUtc == null).ToListAsync(ct);
        var match = codes.FirstOrDefault(r => CryptographicOperations.FixedTimeEquals(r.CodeHash, hash));
        if (match is null)
        {
            return false;
        }

        match.UsedAtUtc = clock.GetUtcNow().UtcDateTime;
        audit.Record(Modules.Users, AuditActions.RecoveryCodeUsed, nameof(AppUser), user.Id.ToString(), data: new { remaining = codes.Count - 1 });
        return true;
    }

    private async Task<IReadOnlyList<string>> ReplaceRecoveryCodesAsync(AppUser user, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        await foreach (var old in db.RecoveryCodes.Where(r => r.UserId == user.Id && r.UsedAtUtc == null).AsAsyncEnumerable().WithCancellation(ct))
        {
            old.UsedAtUtc = now;
        }

        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        var codes = new List<string>(RecoveryCodeCount);
        for (var i = 0; i < RecoveryCodeCount; i++)
        {
            var raw = RandomNumberGenerator.GetString(alphabet, 10);
            codes.Add($"{raw[..5]}-{raw[5..]}");
            db.RecoveryCodes.Add(new RecoveryCode { UserId = user.Id, CodeHash = HashCode(raw) });
        }

        return codes;
    }

    private static string FormatKey(string key)
    {
        var sb = new StringBuilder();
        for (var i = 0; i < key.Length; i += 4)
        {
            sb.Append(key.AsSpan(i, Math.Min(4, key.Length - i))).Append(' ');
        }

        return sb.ToString().TrimEnd().ToLowerInvariant();
    }
}
