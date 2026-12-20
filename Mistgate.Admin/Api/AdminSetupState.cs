namespace Mistgate.Admin.Api;

/// <summary>Whether the first-run setup is still open (no admin account exists).</summary>
public sealed record AdminSetupState(bool SetupRequired);
