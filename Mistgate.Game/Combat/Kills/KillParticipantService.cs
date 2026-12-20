using Mistgate.Config;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Party;
using Mistgate.Game.World;

namespace Mistgate.Game.Combat.Kills;

/// <summary>
/// Who shares a monster kill: the killer plus its living party members in the same zone that are near the kill (in view, or
/// within <see cref="ServerConfig.PartyShareRange"/> when set).
/// </summary>
public sealed class KillParticipantService(PartyRegistry parties, WorldService world, ServerConfig config)
{
    /// <summary>The killer plus its living party members near the kill (same zone; in view, or within PartyShareRange when set).</summary>
    public List<PlayerEntity> Sharers(PlayerEntity killer, Zone zone, MonsterEntity monster)
    {
        var sharers = new List<PlayerEntity> { killer };
        if (parties.Of(killer.CharacterId) is not { } party)
        {
            return sharers;
        }

        foreach (var member in party.Snapshot())
        {
            if (member.CharacterId == killer.CharacterId)
            {
                continue;
            }

            if (world.Find(member.CharacterId) is not { Hp: > 0 } player || player.ZoneUid != zone.Uid)
            {
                continue;
            }

            if (IsNearKill(zone, player, monster))
            {
                sharers.Add(player);
            }
        }

        return sharers;
    }

    private bool IsNearKill(Zone zone, PlayerEntity player, MonsterEntity monster)
    {
        if (config.PartyShareRange > 0)
        {
            return PlanarMath.Dist(player.Position, monster.Position) <= config.PartyShareRange;
        }

        return zone.Aoi.InView(player.Position, monster.Position);
    }
}
