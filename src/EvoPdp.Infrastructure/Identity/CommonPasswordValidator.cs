using Microsoft.AspNetCore.Identity;

namespace EvoPdp.Infrastructure.Identity;

/// <summary>Rejects passwords found in a local list of leaked/common passwords (AC-ID-01). No external calls.</summary>
public sealed class CommonPasswordValidator : IPasswordValidator<AppUser>
{
    private static readonly Lazy<HashSet<string>> List = new(Load);

    public Task<IdentityResult> ValidateAsync(UserManager<AppUser> manager, AppUser user, string? password)
    {
        if (password is null)
        {
            return Task.FromResult(IdentityResult.Failed(new IdentityError { Code = "weak_password" }));
        }

        var lower = password.ToLowerInvariant();
        var leaked = List.Value.Contains(lower) || List.Value.Any(p => p.Length >= 8 && lower.Contains(p, StringComparison.Ordinal));
        var mentionsUser = user.Email is { } email && lower.Contains(email.Split('@')[0].ToLowerInvariant(), StringComparison.Ordinal);
        return Task.FromResult(leaked || mentionsUser
            ? IdentityResult.Failed(new IdentityError { Code = "weak_password", Description = "La contraseña es demasiado común o contiene su usuario." })
            : IdentityResult.Success);
    }

    private static HashSet<string> Load()
    {
        using var stream = typeof(CommonPasswordValidator).Assembly.GetManifestResourceStream("EvoPdp.Infrastructure.Identity.common-passwords.txt");
        if (stream is null)
        {
            return [];
        }

        using var reader = new StreamReader(stream);
        return [.. reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(s => s.ToLowerInvariant())];
    }
}
