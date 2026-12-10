namespace EvoPdp.Domain.Common;

/// <summary>Outcome of an expected flow. Errors are stable snake_case codes.</summary>
public record Result(bool IsSuccess, string? Error)
{
    public static Result Ok() => new(true, null);

    public static Result Fail(string error) => new(false, error);
}

public sealed record Result<T>(bool IsSuccess, string? Error, T? Value) : Result(IsSuccess, Error)
{
    public static Result<T> Ok(T value) => new(true, null, value);

    public static new Result<T> Fail(string error) => new(false, error, default);
}

public static class Errors
{
    public const string NotFound = "not_found";
    public const string InvalidCredentials = "invalid_credentials";
    public const string LockedOut = "locked_out";
    public const string TwoFactorRequired = "2fa_required";
    public const string InvalidCode = "invalid_code";
    public const string DuplicateCode = "duplicate_code";
    public const string InvalidParent = "invalid_parent";
    public const string WeakPassword = "weak_password";
    public const string SelfApprovalForbidden = "self_approval_forbidden";
    public const string Forbidden = "forbidden";
}
