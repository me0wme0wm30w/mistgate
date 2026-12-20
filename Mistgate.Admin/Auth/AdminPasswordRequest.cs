namespace Mistgate.Admin.Auth;

public sealed record AdminPasswordRequest(string CurrentPassword, string NewPassword);
