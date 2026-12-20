using Mistgate.Game.Buffs;
using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Objects;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.DeadValley;

/// <summary>
/// Stat beads in the Dead Valley (<see cref="DeadValleyBeadRulesRegistry"/>): monsters of the valley drop them when they
/// die (their MONSTER_AI drop action, <see cref="RewardBoxDropRegistry"/>), a fighter absorbs one with the ordinary gather
/// cast and its stat buff grows, and a dying fighter loses part of its bead levels, which fall at its death spot as
/// beads for the others to pick up.
/// Restart: transient; beads on the ground and bead buffs are not kept.
/// </summary>
public sealed class DeadValleyBeadRegistry(
    DeadValleyBeadRulesRegistry beadRules,
    BuffLevelRegistry buffLevels,
    WorldObjectRegistry objects,
    RewardBoxDropRegistry rewardBoxes)
{
    /// <summary>STRING_MESSAGE shown when a bead of a maxed stat buff is refused.</summary>
    public const int MaxStackMessage = 1290103;

    public bool IsBead(int objectId) => beadRules.Bead(objectId) is not null;

    /// <summary>The character's bead level: the sum of its stat buff levels.</summary>
    public int Level(long characterId) => Levels(characterId).Values.Sum();

    /// <summary>The bead's stat buff is already at its highest level: the bead cannot be absorbed.</summary>
    public bool Maxed(long characterId, int objectId)
    {
        if (beadRules.Bead(objectId) is not { } bead)
        {
            return false;
        }

        return buffLevels.Level(BuffRegistry.Player(characterId), bead.BuffId) >= buffLevels.MaxLevel(bead.BuffId);
    }

    /// <summary>
    /// The bead cannot be absorbed (its stat buff is at its highest level): the player is told
    /// ("Cannot absorb Stat Beads anymore because you have reached the max stack.") and true is returned.
    /// </summary>
    public async Task<bool> RefuseMaxedAsync(PlayerEntity player, int objectId)
    {
        if (!Maxed(player.CharacterId, objectId))
        {
            return false;
        }

        var notice = new GAME_CLIENT_SYSTEM_MESSAGE { MessageStringId = MaxStackMessage };
        await player.SendToAsync(PacketType.GameClientSystemMessage, notice);

        return true;
    }

    /// <summary>Absorb the bead: its stat buff grows by its levels. Returns true when the buff is now at its highest level.</summary>
    public async Task<bool> AbsorbAsync(PlayerEntity player, int objectId)
    {
        if (beadRules.Bead(objectId) is not { } bead)
        {
            return false;
        }

        var key = BuffRegistry.Player(player.CharacterId);
        var level = await buffLevels.SetLevelAsync(key, bead.BuffId, buffLevels.Level(key, bead.BuffId) + bead.Levels);

        return level >= buffLevels.MaxLevel(bead.BuffId);
    }

    /// <summary>A valley monster died: its bead drops fall around it.</summary>
    public Task<List<WorldObject>> DropFromMonsterAsync(Zone zone, MonsterEntity monster) =>
        rewardBoxes.DropAsync(zone, monster.MonsterId, monster.Position);

    /// <summary>
    /// A fighter died: it loses part of its bead levels and the lost levels fall as beads at its death spot (a fighter
    /// without bead levels drops the static beads). Returns the levels lost per stat buff.
    /// </summary>
    public async Task<List<_buff_lv_info>> LoseAsync(Zone zone, PlayerEntity victim)
    {
        var key = BuffRegistry.Player(victim.CharacterId);
        var levels = Levels(victim.CharacterId);
        var total = levels.Values.Sum();

        if (total == 0)
        {
            await PlaceAsync(zone, victim.Position, beadRules.StaticDrops());
            return [];
        }

        var lost = DeadValleyBeadRulesRegistry.TakeLevels(levels, beadRules.LevelsLost(total));
        foreach (var (buffId, count) in lost)
        {
            await buffLevels.SetLevelAsync(key, buffId, levels[buffId] - count);
        }

        await PlaceAsync(zone, victim.Position, beadRules.DropsFor(lost));

        return lost
            .OrderBy(entry => entry.Key)
            .Select(entry => new _buff_lv_info { BuffId = entry.Key, Lv = entry.Value })
            .ToList();
    }

    private Dictionary<int, int> Levels(long characterId)
    {
        var key = BuffRegistry.Player(characterId);

        return beadRules.BuffIds
            .Select(buffId => (BuffId: buffId, Level: buffLevels.Level(key, buffId)))
            .Where(entry => entry.Level > 0)
            .ToDictionary(entry => entry.BuffId, entry => entry.Level);
    }

    private async Task PlaceAsync(Zone zone, _vector3 at, IEnumerable<int> objectIds)
    {
        foreach (var objectId in objectIds)
        {
            if (objects.PlaceTimed(zone, objectId, at) is { } placed)
            {
                await AoiVisibility.RefreshEntityAsync(zone, placed);
            }
        }
    }
}
