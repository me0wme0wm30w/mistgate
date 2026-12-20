using Mistgate.Domain.Guilds;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.GuildWars;

/// <summary>
/// One war kind's rules (tournament, sabuk, siege, strong point, plunder, dark altar), plugged into the common battle lifecycle of
/// GuildWarService (open at Ready, start at Battle, settle at Ended, close at Idle). Implemented by the per-kind services.
/// </summary>
public interface IGuildWar
{
    GuildWarKind Kind { get; }

    /// <summary>Non-battle phases (application, bracket, auction). Battle phases go through the lifecycle.</summary>
    Task OnPhaseAsync(GuildWarSegment segment) => Task.CompletedTask;

    /// <summary>Create the battlefield(s) of a Ready / Battle segment (none = cancelled).</summary>
    Task<List<GuildWarBattle>> OpenAsync(GuildWarSegment segment);

    /// <summary>Fighting starts: spawn the objectives.</summary>
    Task OnBattleStartAsync(GuildWarBattle battle);

    /// <summary>Per-second step while fighting.</summary>
    Task TickAsync(GuildWarBattle battle, long now) => Task.CompletedTask;

    /// <summary>A war objective's monster fell (score already counted for the killer).</summary>
    Task OnObjectiveKilledAsync(
        GuildWarBattle battle,
        GuildWarObjective objective,
        MonsterEntity monster,
        PlayerEntity killer,
        long guildId);

    /// <summary>A fighter killed an enemy fighter (default: one player-kill point).</summary>
    Task OnPlayerKillAsync(GuildWarBattle battle, PlayerEntity killer, long killerGuild, long victimGuild)
    {
        battle.User(killer.CharacterId, killer.Name, killerGuild, killer.ClassId).Add(1, 0, 0, UnixTime.Now);

        return Task.CompletedTask;
    }

    /// <summary>Time is up / decided: store the result, change owners, mail rewards, show results.</summary>
    Task SettleAsync(GuildWarBattle battle);

    /// <summary>The war's *_ZONE_ENTER_INFO for a player arriving on the battlefield.</summary>
    Task SendZoneEnterInfoAsync(GuildWarBattle battle, PlayerEntity player, long guildId);

    /// <summary>Push the site's new status to everyone online.</summary>
    Task BroadcastStatusAsync(GuildWarSegment segment);

    /// <summary>May a guild not yet listed join an open battlefield (plunder: guild ranking)?</summary>
    Task<PacketError> CanJoinAsync(GuildWarBattle battle, Guild guild) => Task.FromResult(PacketError.None);

    /// <summary>Camp of a guild joining an open battlefield.</summary>
    int JoinCamp => 0;
}
