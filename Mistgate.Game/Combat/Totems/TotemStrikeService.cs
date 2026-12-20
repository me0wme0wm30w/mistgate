using Mistgate.Game.Buffs;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Combat.Passives;
using Mistgate.Game.Combat.Pvp;
using Mistgate.Game.PlayerKill;
using Mistgate.Game.World;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Game.Combat.Totems;

/// <summary>
/// One step of a totem's attack chain (GAME_CLIENT_ATTACK_TOTEM to the players that see the totem). A step aimed at
/// enemies (SKILL_ATTACK.TargetType 1) catches the monsters and players within AttackDistanceMax of the totem, nearest
/// first, at most TargetValue of them (0 = all): with damage numbers it hits them as a skill attack of the owner at the
/// passive's level (the owner's stats, the damage formulas, crowd control, the step's debuffs, kills and their rewards;
/// players only where the PvP rules let the owner hit them), without damage numbers it only lays its Buff column on
/// them (a debuff on a player counts as an aggression, as a hit does). A step aimed at allies lays its buffs on the
/// owner (TargetType 2) or on the owner and its nearby party members (TargetType 3) within range. The owner's triggered
/// passives never fire on a totem's strike.
/// </summary>
public sealed class TotemStrikeService(
    CombatService combat,
    PlayerHitService playerHits,
    PlayerDamageRegistry damage,
    BuffRegistry buffs,
    PassivePartyRegistry party)
{
    private const int OwnerOnly = 2;

    /// <summary>One step of <paramref name="totem"/>, struck for its live <paramref name="owner"/>.</summary>
    public async Task StrikeAsync(PacketContext ctx, Zone zone, PassiveTotem totem, PlayerEntity owner, TotemStep step)
    {
        var row = step.Attack;
        var attack = new _packet_s_attack_totem { TotemUid = totem.Uid, AttackId = step.AttackId, DestPos = totem.Position };
        await zone.SendAllAsync(PacketType.GameClientAttackTotem, attack);

        var strike = Strike(totem, owner, row);

        if (row.Int("TargetType") == TotemPlans.EnemyTargets)
        {
            await StrikeEnemiesAsync(ctx, zone, totem, row, strike);
        }
        else
        {
            await SupportAlliesAsync(totem, owner, row, strike);
        }
    }

    /// <summary>The owner's strike for a step: its stats, the step's damage at the passive's level and the step's effects.</summary>
    public PlayerStrike Strike(PassiveTotem totem, PlayerEntity owner, CsvRow row)
    {
        var stats = buffs.LastStats(owner.CharacterId);
        var fallback = damage.FallbackAttack(owner);
        var casterAttack = Math.Max(stats?.PhysicalAttack ?? fallback, stats?.MagicAttack ?? 0);
        var attackId = row.Int("AttackId");
        var caster = new BuffCaster(EntityTypes.User, (ulong)owner.CharacterId, casterAttack, (uint)attackId);
        IReadOnlyList<SkillAttackEffect> effects = buffs.Data.Attack(attackId) is { } effect ? [effect] : [];

        var split = SkillDamage.FromAttack(row, totem.Level);

        return new PlayerStrike(owner, row.Int("SkillId"), 0, stats, fallback, split, effects, totem.Level, caster, false)
        {
            NoPassives = true,
        };
    }

    private async Task StrikeEnemiesAsync(PacketContext ctx, Zone zone, PassiveTotem totem, CsvRow row, PlayerStrike strike)
    {
        var radius = row.Float("AttackDistanceMax");
        var monsters = zone.Monsters.Values
            .Where(monster => !monster.Dead && PlanarMath.Dist(monster.Position, totem.Position) <= radius)
            .Select(monster => (Entity: (object)monster, Distance: PlanarMath.Dist(monster.Position, totem.Position)));
        var players = zone.Players.Values
            .Where(player => player.CharacterId != strike.Attacker.CharacterId && player.Hp > 0)
            .Where(player => PlanarMath.Dist(player.Position, totem.Position) <= radius)
            .Select(player => (Entity: (object)player, Distance: PlanarMath.Dist(player.Position, totem.Position)));

        var maxTargets = row.Int("TargetValue");
        var caught = monsters.Concat(players)
            .OrderBy(target => target.Distance)
            .Take(maxTargets > 0 ? maxTargets : int.MaxValue)
            .Select(target => target.Entity)
            .ToList();

        if (!strike.Damage.IsEmpty)
        {
            await combat.StrikeMonstersAsync(ctx, zone, strike, caught.OfType<MonsterEntity>());
            await playerHits.HitVictimsAsync(zone, strike, caught.OfType<PlayerEntity>());
            return;
        }

        await DebuffAsync(zone, strike, caught);
    }

    /// <summary>A step without damage numbers: its buffs on the monsters caught and on the players the owner may hit.</summary>
    private async Task DebuffAsync(Zone zone, PlayerStrike strike, List<object> caught)
    {
        var buffIds = strike.Effects.SelectMany(effect => effect.Buffs).Distinct().ToList();

        foreach (var monster in caught.OfType<MonsterEntity>())
        {
            foreach (var buffId in buffIds)
            {
                await buffs.AttachAsync(monster, buffId, strike.SkillLevel, strike.Caster);
            }
        }

        foreach (var player in caught.OfType<PlayerEntity>())
        {
            var kind = await playerHits.DecideAsync(zone, strike.Attacker, player);
            if (kind == PvpHitKind.Denied)
            {
                continue;
            }

            await playerHits.MarkAggressionAsync(zone, strike.Attacker, player, kind);

            foreach (var buffId in buffIds)
            {
                await buffs.AttachAsync(BuffRegistry.Player(player.CharacterId), buffId, strike.SkillLevel, strike.Caster);
            }
        }
    }

    private async Task SupportAlliesAsync(PassiveTotem totem, PlayerEntity owner, CsvRow row, PlayerStrike strike)
    {
        var radius = row.Float("AttackDistanceMax");
        var allies = row.Int("TargetType") == OwnerOnly ? [owner] : party.WithOwner(owner);
        var inRange = allies.Where(ally => ally.Hp > 0 && PlanarMath.Dist(ally.Position, totem.Position) <= radius);
        var buffIds = strike.Effects.SelectMany(effect => effect.Buffs).Distinct().ToList();

        foreach (var ally in inRange)
        {
            foreach (var buffId in buffIds)
            {
                await buffs.AttachAsync(BuffRegistry.Player(ally.CharacterId), buffId, strike.SkillLevel, strike.Caster);
            }
        }
    }
}
