using Mistgate.Domain.Skills;
using Mistgate.Game.Skills;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Combat;

/// <summary>
/// Casting needs the skill: a skill the character never learned is refused, while its class's normal attacks
/// (SkillType 0) and evades (SkillType 2) are always available, and another class's ones are not. In Dead Valley the
/// class's preset skills (DEAD_VALLEY_CHARACTER.PlayerSkill01..13) are castable without being learned.
/// </summary>
public sealed class SkillOwnershipTests : IAsyncLifetime
{
    private const int FieldStage = 101003010;

    /// <summary>The Dead Valley stage (DEAD_VALLEY_INFO.StageId).</summary>
    private const int ValleyStage = 201600010;

    /// <summary>Void Slash, a Warrior starting skill.</summary>
    private const int LearnedSkill = 1102;

    private TestServer _server = null!;
    private TestClient _warrior = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _warrior = _server.Connect(await _server.CreateCharacterAsync(classId: 1, level: 50));
        await _server.WithDbAsync(db =>
        {
            db.Skills.Add(new CharacterSkill { CharacterId = _warrior.CharacterId, SkillIndex = LearnedSkill, SkillLevel = 1 });

            return db.SaveChangesAsync();
        });

        await EnterAsync(FieldStage);
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private async Task EnterAsync(int stageId)
    {
        var world = _server.Get<WorldService>();
        var player = new PlayerEntity
        {
            Session = _warrior.Session,
            ZoneUid = 0,
            CharacterId = _warrior.CharacterId,
            Name = $"T{_warrior.CharacterId}",
            ClassId = 1,
            Level = 50,
            Hp = 100_000,
            MaxHp = 100_000,
            Position = new _vector3(),
        };
        await world.EnterAsync(player, world.ZoneFor(stageId));
    }

    private async Task<int> CastAsync(int skillId)
    {
        var result = 0;
        var definition = TestServer.Data.Table("SKILL").Find("SkillId", skillId)!;

        await _warrior.RunAsync<SkillCastService>(async (cast, _) =>
            result = (await cast.BeginAsync(_warrior.CharacterId, definition, skillId)).Result);

        return result;
    }

    /// <summary>A learned skill (1102), the class's normal attack (10010) and evade (19010).</summary>
    [GameDataTheory]
    [InlineData(1102)]
    [InlineData(10010)]
    [InlineData(19010)]
    public async Task Learned_skills_and_the_class_basics_are_not_refused_as_unlearned(int skillId)
    {
        Assert.NotEqual((int)PacketError.SkillNotLearn, await CastAsync(skillId));
    }

    /// <summary>A skill not learned yet (1601), another class's normal attack (20010) and skill (2101).</summary>
    [GameDataTheory]
    [InlineData(1601)]
    [InlineData(20010)]
    [InlineData(2101)]
    public async Task Skills_the_character_does_not_have_are_refused(int skillId)
    {
        Assert.Equal((int)PacketError.SkillNotLearn, await CastAsync(skillId));
    }

    /// <summary>Spinning Slash (1601) is a Warrior preset of the valley (PlayerSkill09, level 8), not learned here.</summary>
    [GameDataFact]
    public async Task Dead_valley_presets_are_castable_in_the_valley_only()
    {
        Assert.Equal((int)PacketError.SkillNotLearn, await CastAsync(1601));

        await _server.Get<WorldService>().LeaveAsync(_server.Get<WorldService>().Find(_warrior.CharacterId)!, 0);
        await EnterAsync(ValleyStage);

        Assert.NotEqual((int)PacketError.SkillNotLearn, await CastAsync(1601));
        Assert.Equal((int)PacketError.SkillNotLearn, await CastAsync(2101));
    }
}
