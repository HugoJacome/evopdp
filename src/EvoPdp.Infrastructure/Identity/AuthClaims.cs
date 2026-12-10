namespace EvoPdp.Infrastructure.Identity;

public static class AuthClaims
{
    public const string TenantId = "tenant_id";
    public const string SessionId = "sid";

    /// <summary>"1" when the session was opened with a second factor.</summary>
    public const string Mfa = "mfa";

    public const string AuthScheme = "EvoPdp.Auth";
    public const string PendingScheme = "EvoPdp.Pending2fa";
}
