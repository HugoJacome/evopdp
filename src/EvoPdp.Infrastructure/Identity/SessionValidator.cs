using System.Security.Claims;
using EvoPdp.Application.Abstractions;
using EvoPdp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EvoPdp.Infrastructure.Identity;

/// <summary>
/// Runs on every authenticated request: sets the tenant context from the cookie and checks the server-side
/// session (revoked or idle longer than the tenant's timeout ⇒ rejected, AC-ID-05).
/// </summary>
public sealed class SessionValidator(AppDbContext db, ITenantContext tenant, TimeProvider clock)
{
    public async Task<bool> ValidateAsync(ClaimsPrincipal principal, CancellationToken ct)
    {
        if (!Guid.TryParse(principal.FindFirstValue(AuthClaims.TenantId), out var tenantId)
            || !Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
            || !Guid.TryParse(principal.FindFirstValue(AuthClaims.SessionId), out var sessionId))
        {
            return false;
        }

        tenant.Set(tenantId, userId);
        var session = await db.Sessions.SingleOrDefaultAsync(s => s.Id == sessionId && s.UserId == userId, ct);
        var timeout = await db.TenantSettings.Select(s => s.SessionTimeoutMinutes).SingleOrDefaultAsync(ct);
        var now = clock.GetUtcNow().UtcDateTime;
        if (session is null || !session.IsActive(now, TimeSpan.FromMinutes(Math.Max(timeout, 1))))
        {
            return false;
        }

        if (now - session.LastSeenAtUtc > TimeSpan.FromSeconds(30))
        {
            await db.Sessions.Where(s => s.Id == sessionId)
                .ExecuteUpdateAsync(u => u.SetProperty(s => s.LastSeenAtUtc, now), ct);
        }

        return true;
    }
}
