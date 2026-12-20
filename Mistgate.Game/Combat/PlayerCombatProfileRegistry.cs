using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Mistgate.Game.Stats;
using Mistgate.Game.World;

namespace Mistgate.Game.Combat;

/// <summary>
/// Defensive stats of online characters as monster attacks see them (refreshed on zone enter, attacks and buff changes).
/// Restart: transient; recomputed when the character enters a zone.
/// </summary>
public sealed class PlayerCombatProfileRegistry(IServiceScopeFactory scopes, ILogger<PlayerCombatProfileRegistry> log)
{
    private readonly ConcurrentDictionary<long, PlayerCombatProfile> _profiles = new();

    public PlayerCombatProfile? Of(long characterId) => _profiles.GetValueOrDefault(characterId);

    public void SetProfile(long characterId, CharacterStats stats)
    {
        _profiles[characterId] = new PlayerCombatProfile(
            stats.PhysicalDefense,
            stats.MagicDefense,
            stats.Evasion,
            stats.AvoidCritical,
            stats.CriticalDamageReduction,
            stats.MonsterDefense,
            stats.BossDefense,
            stats.AllDefense)
        {
            DodgeVsMonster = stats.Get(StatusId.DodgeVsNormalMonster),
            DefSkill = stats.SkillDefense,
            DefNormalAttack = stats.Get(StatusId.DefNormalAtkDamage),
            MonDefense = stats.Get(StatusId.MonDefense),
            Triggers = stats.ConditionalPassives,
        };
    }

    /// <summary>Compute the character's stats now (also raises the live max HP when it grew).</summary>
    public async Task RefreshAsync(PlayerEntity player)
    {
        try
        {
            using var scope = scopes.CreateScope();
            var statsService = scope.ServiceProvider.GetRequiredService<CharacterStatsService>();

            var stats = await statsService.ComputeAsync(player.CharacterId);
            if (stats is null)
            {
                return;
            }

            SetProfile(player.CharacterId, stats);

            if (stats.MaxHp > player.MaxHp)
            {
                player.MaxHp = stats.MaxHp;
            }
        }
        catch (Exception exception)
        {
            log.LogDebug(exception, "monsters: stats for {Name} unavailable", player.Name);
        }
    }
}
