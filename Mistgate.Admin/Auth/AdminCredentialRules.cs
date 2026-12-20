using System.Text.RegularExpressions;

namespace Mistgate.Admin.Auth;

/// <summary>What admin usernames and passwords must look like (null = acceptable, else why not).</summary>
public static partial class AdminCredentialRules
{
    public const int MinPasswordLength = 10;
    public const int MaxPasswordLength = 256;

    public static string? UsernameProblem(string? username) =>
        username is not null && UsernamePattern().IsMatch(username)
            ? null
            : "username must be 3-64 letters, digits, '.', '_' or '-'";

    public static string? PasswordProblem(string? password) =>
        password is { Length: >= MinPasswordLength and <= MaxPasswordLength }
            ? null
            : $"password must be {MinPasswordLength}-{MaxPasswordLength} characters";

    [GeneratedRegex("^[A-Za-z0-9._-]{3,64}$")]
    private static partial Regex UsernamePattern();
}
