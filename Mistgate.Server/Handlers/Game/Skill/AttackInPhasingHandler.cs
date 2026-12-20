using Mistgate.Domain.Characters;
using Mistgate.Game.Characters;
using Mistgate.Game.Combat;
using Mistgate.Game.World;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;
using CharacterRecord = Mistgate.Domain.Characters.Character;

namespace Mistgate.Server.Handlers.Game.Skill;

/// <summary>
/// CLIENT_GAME_ATTACK_IN_PHASING (combat inside a solo phasing instance) -> GAME_CLIENT_STRUCK_IN_PHASING with the
/// damage
/// dealt and the remaining HP of each target. Monster HP/attack come from MONSTER_PHASING; player damage from LEVEL.
/// </summary>
[Packet(PacketType.ClientGameAttackInPhasing)]
public sealed class AttackInPhasingHandler(
    PhasingRegistry phasing,
    CharacterService characters,
    GameTables data,
    WorldService world)
    : PacketHandler<_packet_c_attack_in_phasing>
{
    private const int AttackerUser = 1;

    /// <summary>LEVEL row ids are ClassId * 1000 + Level.</summary>
    private const int LevelRowClassStride = 1000;

    private const int PlayerDamageMultiplier = 3;
    private const int PlayerDamageBonus = 50;
    private const int MonsterDamageDivisor = 4;

    public override async Task HandleAsync(PacketContext ctx, _packet_c_attack_in_phasing req)
    {
        if (ctx.Session.CharacterId is not { } characterId
            || await characters.FindAsync(characterId) is not { } character)
        {
            return;
        }

        var reply = new _packet_s_struck_in_phasing
        {
            Skillid = req.Skill,
            AttackerType = req.AttackerType,
            Attacker = req.Attacker,
        };

        if (req.AttackerType == AttackerUser || req.Attacker == (ulong)characterId)
        {
            PlayerHitsMonsters(req, characterId, character, reply);
        }
        else
        {
            MonsterHitsPlayer(req, characterId, character, reply);
        }

        await ctx.SendAsync(PacketType.GameClientStruckInPhasing, reply);
    }

    private void PlayerHitsMonsters(
        _packet_c_attack_in_phasing req,
        long characterId,
        CharacterRecord character,
        _packet_s_struck_in_phasing reply)
    {
        var level = data.Table("LEVEL").Find("RowId", character.ClassId * LevelRowClassStride + character.Level);
        var power = Math.Max(level?.Int("PhysicalAttack") ?? 0, level?.Int("MagicAttack") ?? 0);
        var damage = Math.Max(1, power * PlayerDamageMultiplier + PlayerDamageBonus);

        foreach (var target in req.Targets)
        {
            var remainingHp = phasing.Damage(characterId, target.Targettype, target.Targetid, target.Targetindex, damage);

            reply.Damages.Add(new _phasing_target_damage
            {
                Targettype = target.Targettype,
                Targetid = target.Targetid,
                Damage = damage,
                Hp = remainingHp,
            });
        }
    }

    private void MonsterHitsPlayer(
        _packet_c_attack_in_phasing req,
        long characterId,
        CharacterRecord character,
        _packet_s_struck_in_phasing reply)
    {
        // Phasing fights are scripted: never let the player die.
        var player = world.Find(characterId);
        var damage = Math.Max(1, phasing.Attack((int)req.Attacker) / MonsterDamageDivisor);

        foreach (var target in req.Targets)
        {
            var remainingHp = Math.Max(1, character.Vitals.Hp - damage);
            if (player is not null)
            {
                player.TakeDamage(damage, floorHp: 1);
                remainingHp = player.Hp;
            }

            reply.Damages.Add(new _phasing_target_damage
            {
                Targettype = target.Targettype,
                Targetid = target.Targetid,
                Damage = damage,
                Hp = remainingHp,
            });
        }
    }
}
