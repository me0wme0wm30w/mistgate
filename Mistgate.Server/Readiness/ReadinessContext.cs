using Mistgate.Config;

namespace Mistgate.Server.Readiness;

/// <summary>
/// What <see cref="ReadinessCheck"/> looks at: the effective settings, the GameData folder the server reads, and whether an
/// admin account exists (null = not known, the check is skipped).
/// </summary>
public sealed record ReadinessContext(ServerConfig Config, string GameDataDir, bool? HasAdminAccount = null);
