using Microsoft.Extensions.DependencyInjection;
using Mistgate.Game.GuildWars.Altars;
using Mistgate.Game.GuildWars.Plunder;
using Mistgate.Game.GuildWars.Sabuk;
using Mistgate.Game.GuildWars.Siege;
using Mistgate.Game.GuildWars.StrongPoints;
using Mistgate.Game.GuildWars.Tournament;

namespace Mistgate.Game.GuildWars;

/// <summary>
/// The rules of a war kind (<see cref="IGuildWar"/>), resolved lazily from the request scope so the per-kind services can depend on
/// the shared lifecycle (<see cref="GuildWarService"/>) without a constructor cycle.
/// </summary>
public sealed class GuildWarKindService(IServiceProvider services)
{
    public IGuildWar For(GuildWarKind kind) => kind switch
    {
        GuildWarKind.Tournament => services.GetRequiredService<GuildTournamentService>(),
        GuildWarKind.Sabuk => services.GetRequiredService<SabukService>(),
        GuildWarKind.Siege => services.GetRequiredService<SiegeWarService>(),
        GuildWarKind.StrongPoint => services.GetRequiredService<StrongPointWarService>(),
        GuildWarKind.Plunder => services.GetRequiredService<PlunderWarService>(),
        GuildWarKind.DarkAltar => services.GetRequiredService<DarkAltarWarService>(),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "unknown guild war"),
    };
}
