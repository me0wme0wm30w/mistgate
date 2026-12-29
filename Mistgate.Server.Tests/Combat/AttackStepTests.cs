using Mistgate.Domain.Skills;
using Mistgate.Game.Buffs;
using Mistgate.Game.Combat;
using Mistgate.Game.Stats;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Skill;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Combat;

/// <summary>
/// The steps of a cast through CLIENT_GAME_ATTACK / CLIENT_GAME_ATTACK_CHAIN: the first step (0 or 1) opens the cast
/// after the use checks; a later step is accepted only for the open cast of the same skill, once per step number (in any
/// order) within the skill's AttackLink count and its animation time, and while the caster is alive, not crowd
/// controlled and not silenced.
/// Normal attacks have no cooldown but their steps are paced by their animation. A refused step does nothing: no attack
/// broadcast, no self buff, no rage. Real SKILL / SKILL_ATTACK rows of the Warrior.
/// </summary>
public sealed class AttackStepTests : IAsyncLifetime
{
    private const int FieldStage = 101003010;
    private const int Warrior = 1;

    /// <summary>Void Slash: four AttackLink steps, AttackAniTime 1.5 s, a mana cost and a cooldown.</summary>
    private const int FourStepSkill = 1102;

    /// <summary>A two-step skill whose second step (110101) puts the self buff 11012 on the caster and gives rage.</summary>
    private const int SelfBuffSkill = 1101;

    private const int SelfBuffOfStepTwo = 11012;

    /// <summary>The Warrior's first normal attack: two steps in 0.71 s.</summary>
    private const int NormalAttack = 10010;

    private TestServer _server = null!;
    private TestClient _warrior = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _warrior = _server.Connect(await _server.CreateCharacterAsync(classId: Warrior, level: 50));
        await _server.WithDbAsync(db =>
        {
            db.Skills.Add(new CharacterSkill { CharacterId = _warrior.CharacterId, SkillIndex = FourStepSkill, SkillLevel = 1 });
            db.Skills.Add(new CharacterSkill { CharacterId = _warrior.CharacterId, SkillIndex = SelfBuffSkill, SkillLevel = 1 });

            return db.SaveChangesAsync();
        });

        var world = _server.Get<WorldService>();
        var player = new PlayerEntity
        {
            Session = _warrior.Session,
            ZoneUid = 0,
            CharacterId = _warrior.CharacterId,
            Name = $"T{_warrior.CharacterId}",
            ClassId = Warrior,
            Level = 50,
            Hp = 100_000,
            MaxHp = 100_000,
            Position = new _vector3(),
        };
        await world.EnterAsync(player, world.ZoneFor(FieldStage));
        _warrior.ClearSent();
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private PlayerEntity Player => _server.Get<WorldService>().Find(_warrior.CharacterId)!;

    private IReadOnlyList<GAME_CLIENT_SKILL_ERROR> Errors =>
        _warrior.Received<GAME_CLIENT_SKILL_ERROR>(PacketType.GameClientSkillError);

    private IReadOnlyList<_packet_s_attack> Attacks => _warrior.Received<_packet_s_attack>(PacketType.GameClientAttack);

    private Task AttackAsync(int skillId, uint step)
    {
        var request = new _packet_c_attack { Skill = skillId, CurSkillStep = step, AttackId = skillId, LocStart = new _vector3() };

        return _warrior.SendAsync<AttackHandler>(request);
    }

    /// <summary>An attack as the client sends it: no step number, the step told by its attack id alone.</summary>
    private Task AttackByIdAsync(int skillId, int attackId)
    {
        var request = new _packet_c_attack { Skill = skillId, AttackId = attackId, LocStart = new _vector3() };

        return _warrior.SendAsync<AttackHandler>(request);
    }

    private Task ChainAsync(int skillId, uint step)
    {
        var request = new CLIENT_GAME_ATTACK_CHAIN { Skill = skillId, CurSkillStep = step, AttackId = skillId, LocStart = new _vector3() };

        return _warrior.SendAsync<AttackChainHandler>(request);
    }

    private async Task<int> RefusalOfAsync(Func<Task> send)
    {
        _warrior.ClearSent();
        await send();

        Assert.Empty(Attacks);

        return Assert.Single(Errors).Result;
    }

    private async Task AcceptedAsync(Func<Task> send)
    {
        _warrior.ClearSent();
        await send();

        Assert.Empty(Errors);
        Assert.Single(Attacks);
    }

    [GameDataFact]
    public async Task Steps_without_a_step_number_are_told_by_their_attack_id()
    {
        await AcceptedAsync(() => AttackByIdAsync(FourStepSkill, 110201));
        var manaAfterCast = _server.Get<VitalsRegenRegistry>().Find(_warrior.CharacterId)?.Mana;

        await AcceptedAsync(() => AttackByIdAsync(FourStepSkill, 110202));
        await AcceptedAsync(() => AttackByIdAsync(FourStepSkill, 110204));

        Assert.Equal(manaAfterCast, _server.Get<VitalsRegenRegistry>().Find(_warrior.CharacterId)?.Mana);
        Assert.Equal((int)PacketError.SkillNextAttackLink, await RefusalOfAsync(() => AttackByIdAsync(FourStepSkill, 110202)));
        Assert.Equal((int)PacketError.SkillCooltime, await RefusalOfAsync(() => AttackByIdAsync(FourStepSkill, 110201)));
    }

    [GameDataFact]
    public async Task A_later_step_without_an_open_cast_is_refused()
    {
        Assert.Equal((int)PacketError.SkillNextAttackLink, await RefusalOfAsync(() => AttackAsync(FourStepSkill, 2)));
        Assert.Equal((int)PacketError.SkillNextAttackLink, await RefusalOfAsync(() => ChainAsync(FourStepSkill, 2)));
    }

    [GameDataFact]
    public async Task Every_step_of_a_cast_is_accepted_once_and_in_order_up_to_the_link_count()
    {
        for (uint step = 1; step <= 4; step++)
        {
            var current = step;
            await AcceptedAsync(() => AttackAsync(FourStepSkill, current));
        }

        Assert.Equal((int)PacketError.SkillNextAttackLink, await RefusalOfAsync(() => AttackAsync(FourStepSkill, 5)));
    }

    [GameDataFact]
    public async Task Steps_may_come_skipped_or_reordered_but_each_only_once()
    {
        await AcceptedAsync(() => AttackAsync(FourStepSkill, 1));

        await AcceptedAsync(() => AttackAsync(FourStepSkill, 3));
        await AcceptedAsync(() => AttackAsync(FourStepSkill, 2));
        Assert.Equal((int)PacketError.SkillNextAttackLink, await RefusalOfAsync(() => AttackAsync(FourStepSkill, 2)));
        Assert.Equal((int)PacketError.SkillNextAttackLink, await RefusalOfAsync(() => ChainAsync(FourStepSkill, 3)));
        await AcceptedAsync(() => AttackAsync(FourStepSkill, 4));
    }

    [GameDataFact]
    public async Task Leaving_the_game_ends_the_open_cast_but_keeps_the_cooldown()
    {
        await AcceptedAsync(() => AttackAsync(FourStepSkill, 1));

        await _server.Get<WorldService>().LeaveAsync(Player, 0);

        Assert.Null(_server.Get<CombatStateRegistry>().Cast(_warrior.CharacterId));

        // logging out ends the cast but never resets the skill's cooldown
        Assert.True(_server.Get<CombatStateRegistry>().IsCooling(_warrior.CharacterId, FourStepSkill));
    }

    [GameDataFact]
    public async Task A_step_of_another_skill_than_the_open_cast_is_refused()
    {
        await AcceptedAsync(() => AttackAsync(FourStepSkill, 1));

        Assert.Equal((int)PacketError.SkillNextAttackLink, await RefusalOfAsync(() => AttackAsync(SelfBuffSkill, 2)));
    }

    [GameDataFact]
    public async Task The_cast_closes_once_its_animation_is_over()
    {
        await AcceptedAsync(() => AttackAsync(FourStepSkill, 1));
        _server.Clock.Advance(TimeSpan.FromSeconds(3));

        Assert.Equal((int)PacketError.SkillNextAttackLink, await RefusalOfAsync(() => AttackAsync(FourStepSkill, 2)));
    }

    [GameDataFact]
    public async Task A_chain_continues_the_open_cast()
    {
        await AcceptedAsync(() => AttackAsync(FourStepSkill, 1));

        _warrior.ClearSent();
        await ChainAsync(FourStepSkill, 2);

        Assert.Empty(Errors);
        Assert.Single(_warrior.Received<GAME_CLIENT_ATTACK_CHAIN>(PacketType.GameClientAttackChain));
    }

    [GameDataFact]
    public async Task Crowd_control_silence_and_death_stop_the_next_step()
    {
        var self = BuffRegistry.Player(_warrior.CharacterId);
        var buffs = _server.Get<BuffRegistry>();

        await AcceptedAsync(() => AttackAsync(FourStepSkill, 1));
        buffs.Disable(self, TimeSpan.FromSeconds(10), 2);
        Assert.Equal((int)PacketError.SkillCannotUseCrowdControl, await RefusalOfAsync(() => AttackAsync(FourStepSkill, 2)));

        _server.Get<BuffStateRegistry>().ClearDisable(self);
        Player.Hp = 0;
        Assert.Equal((int)PacketError.SkillCannotUse, await RefusalOfAsync(() => AttackAsync(FourStepSkill, 2)));
    }

    [GameDataFact]
    public async Task A_refused_step_puts_no_self_buff_on_the_caster_and_gives_no_rage()
    {
        var vitals = _server.Get<VitalsRegenRegistry>();
        var stats = new CharacterStats(Warrior, 50, new Dictionary<int, long> { [StatusId.MaxHp] = 1000 }, 0);
        vitals.Update(_warrior.CharacterId, stats, 0, 0, rage: 0, stageId: FieldStage);

        await RefusalOfAsync(() => AttackAsync(SelfBuffSkill, 2));

        Assert.False(_server.Get<BuffRegistry>().Has(BuffRegistry.Player(_warrior.CharacterId), SelfBuffOfStepTwo));
        Assert.Equal(0, vitals.Find(_warrior.CharacterId)!.Rage);
    }

    [GameDataFact]
    public async Task Normal_attack_steps_are_paced_by_their_animation()
    {
        await AcceptedAsync(() => AttackAsync(NormalAttack, 1));

        Assert.Equal((int)PacketError.SkillCooltime, await RefusalOfAsync(() => AttackAsync(NormalAttack, 2)));

        _server.Clock.Advance(TimeSpan.FromMilliseconds(250));
        await AcceptedAsync(() => AttackAsync(NormalAttack, 2));

        Assert.Equal((int)PacketError.SkillCooltime, await RefusalOfAsync(() => AttackAsync(NormalAttack, 1)));
    }

    [GameDataFact]
    public async Task The_next_skill_of_the_basic_attack_combo_follows_at_once()
    {
        const int NextComboAttack = 10020;

        await AcceptedAsync(() => AttackAsync(NormalAttack, 1));
        _server.Clock.Advance(TimeSpan.FromMilliseconds(250));
        await AcceptedAsync(() => AttackAsync(NormalAttack, 2));

        // the real client sends the combo's next skill a few milliseconds after the last hit
        await AcceptedAsync(() => AttackAsync(NextComboAttack, 1));
    }
}
