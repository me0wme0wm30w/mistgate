namespace Mistgate.Admin.Auth;

/// <summary>First-run setup: the one-time setup token and the first owner account.</summary>
public sealed record AdminSetupRequest(string Token, string Username, string Password);
