namespace Mistgate.Admin.Outcomes;

/// <summary>Result of an admin action: its value, or the failure and a message for the operator.</summary>
public sealed record AdminOutcome<T>(T? Value, AdminFailure Failure, string? Error)
{
    public bool Succeeded => Failure == AdminFailure.None;

    public static AdminOutcome<T> Ok(T value) => new(value, AdminFailure.None, null);

    public static AdminOutcome<T> Fail(AdminFailure failure, string error) => new(default, failure, error);

    public static AdminOutcome<T> Invalid(string error) => Fail(AdminFailure.Invalid, error);

    public static AdminOutcome<T> NotFound(string error) => Fail(AdminFailure.NotFound, error);

    public static AdminOutcome<T> Conflict(string error) => Fail(AdminFailure.Conflict, error);

    /// <summary>The same outcome with its value converted (e.g. an entity to its view).</summary>
    public AdminOutcome<TView> Map<TView>(Func<T, TView> convert) =>
        Succeeded ? AdminOutcome<TView>.Ok(convert(Value!)) : AdminOutcome<TView>.Fail(Failure, Error ?? "");
}
