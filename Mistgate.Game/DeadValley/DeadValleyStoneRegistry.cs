using Mistgate.Config;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Rolls;
using Mistgate.Game.World;

namespace Mistgate.Game.DeadValley;

/// <summary>
/// The Cintamani Stones of running Dead Valley battles (checked by <see cref="DeadValleyWaveRegistry"/> every second): a
/// stone stands on every stone spot from the start of the battle; a destroyed stone is replaced
/// <see cref="ServerConfig.DeadValleyStoneRespawnSeconds"/> later by a stone picked from
/// <see cref="ServerConfig.DeadValleyStoneMix"/>, until the battle time is over.
/// </summary>
public sealed class DeadValleyStoneRegistry(DeadValleyWaveRulesRegistry waveRules, MonsterAiRegistry monsters, ServerConfig config)
{
    /// <summary>One check of the stone spots of a running battle at <paramref name="now"/>.</summary>
    public async Task KeepAsync(Zone zone, DeadValleyWaveState state, DateTime now)
    {
        var respawn = TimeSpan.FromSeconds(Math.Max(1, config.DeadValleyStoneRespawnSeconds));
        var spots = waveRules.StoneSpots;

        for (var i = 0; i < spots.Count; i++)
        {
            if (state.Stones.TryGetValue(i, out var stone))
            {
                var standing = zone.Monsters.GetValueOrDefault(stone.Uid);
                if (standing is { Dead: false })
                {
                    continue;
                }

                var goneSince = stone.GoneSince ?? standing?.DiedAt ?? now;
                state.Stones[i] = (stone.Uid, goneSince);
                if (now < goneSince + respawn)
                {
                    continue;
                }

                await monsters.DespawnAsync(zone, stone.Uid);
            }

            if (PickStone() is not { } monsterId)
            {
                return;
            }

            if (await monsters.SpawnAsync(zone, waveRules.StoneAt(spots[i], monsterId)) is { } fresh)
            {
                state.Stones[i] = (fresh.Uid, null);
            }
        }
    }

    /// <summary>A stone MONSTER id by the operator's mix (null = no stone configured).</summary>
    private int? PickStone()
    {
        var mix = config.DeadValleyStoneMix
            .Select(entry => (Id: int.TryParse(entry.Key, out var id) ? id : 0, Weight: entry.Value))
            .Where(entry => entry.Id > 0 && entry.Weight > 0)
            .ToList();

        var index = WeightedRoll.Index(mix, entry => entry.Weight, ZeroWeightFallback.None);

        return index < 0 ? null : mix[index].Id;
    }
}
