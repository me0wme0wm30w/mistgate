using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Characters;
using Mistgate.Domain.Guilds;
using Mistgate.Domain.PlayerKill;
using Mistgate.Game.Buffs;
using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Pvp;
using Mistgate.Game.DeadValley;
using Mistgate.Game.Duel;
using Mistgate.Game.PlayerKill;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;
using static Mistgate.Server.Tests.Buffs.BuffTestDefs;

namespace Mistgate.Server.Tests.PlayerKill;

/// <summary>
/// Two players in one zone hitting each other through PlayerHitService: PK modes, stage rules, guild protection, duels,
/// Dead Valley teams, the kill (death with its killer, alignment points, PK results and history) and aggressor marks.
/// The zones are stand-alone ones, so no world tick touches them.
/// </summary>
public sealed class PlayerHitServiceTests : IAsyncLifetime
{
    /// <summary>An open field where players may fight and kills move alignment points.</summary>
    private const int PvpField = 300330;

    /// <summary>A stage where players may not fight.</summary>
    private const int SafeStage = 1001;

    private const int Peaceful = 1, Lawful = 2, Hostile = 3, Carnage = 4;
    private const int MaxTries = 60;
    private const int HealthyHp = 1_000_000;
    private const int SimultaneousBlows = 16;

    private TestServer _server = null!;
    private TestClient _attackerClient = null!;
    private TestClient _victimClient = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _attackerClient = _server.Connect(await _server.CreateCharacterAsync(level: 50));
        _victimClient = _server.Connect(await _server.CreateCharacterAsync(classId: 3, level: 50));
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private static PlayerEntity Enter(Zone zone, TestClient client, int hp)
    {
        var player = new PlayerEntity
        {
            Session = client.Session,
            CharacterId = client.CharacterId,
            ZoneUid = zone.Uid,
            Name = $"P{client.CharacterId}",
            Level = 50,
            Hp = hp,
            MaxHp = Math.Max(hp, HealthyHp),
        };
        zone.Players[player.CharacterId] = player;

        return player;
    }

    private Task SetProfileAsync(long characterId, int mode, int points = 0) =>
        _server.WithDbAsync(async db =>
        {
            var profile = await db.Set<CharacterProfile>().FirstOrDefaultAsync(row => row.CharacterId == characterId);
            if (profile is null)
            {
                profile = new CharacterProfile { CharacterId = characterId };
                db.Set<CharacterProfile>().Add(profile);
            }

            profile.PlayerKillMode = mode;
            profile.AlignmentPoints = points;
            await db.SaveChangesAsync();
        });

    private Task<CharacterProfile> ProfileAsync(long characterId) =>
        _server.WithDbAsync(db => db.Set<CharacterProfile>().AsNoTracking().FirstAsync(row => row.CharacterId == characterId));

    private static PlayerStrike Strike(PlayerEntity attacker) => new(
        attacker,
        0,
        1,
        null,
        500,
        SkillDamage.None,
        [],
        1,
        new BuffCaster(EntityTypes.User, (ulong)attacker.CharacterId, 500),
        false);

    private Task HitOnceAsync(Zone zone, PlayerEntity attacker, PlayerEntity victim)
    {
        var target = new _attack_target_info { Targettype = EntityTypes.User, Targetid = (ulong)victim.CharacterId };

        return _attackerClient.RunAsync<PlayerHitService>((hits, _) => hits.HitTargetsAsync(zone, Strike(attacker), [target]));
    }

    /// <summary>Hits until one lands (a hit can miss) or the tries run out.</summary>
    private async Task HitUntilAsync(Zone zone, PlayerEntity attacker, PlayerEntity victim, Func<bool> done)
    {
        for (var i = 0; i < MaxTries && !done(); i++)
        {
            await HitOnceAsync(zone, attacker, victim);
        }
    }

    [GameDataFact]
    public async Task A_hostile_player_hurts_a_stranger_the_victim_sees_it_and_the_attacker_turns_aggressor()
    {
        var zone = new Zone(91_001, PvpField);
        var attacker = Enter(zone, _attackerClient, HealthyHp);
        var victim = Enter(zone, _victimClient, HealthyHp);
        await SetProfileAsync(attacker.CharacterId, Hostile);

        await HitUntilAsync(zone, attacker, victim, () => victim.Hp < HealthyHp);

        Assert.True(victim.Hp < HealthyHp);
        var struck = _victimClient.Received<_packet_s_struck>(PacketType.GameClientStruck).Last();
        Assert.Equal(EntityTypes.User, struck.AttackerType);
        Assert.Equal((ulong)attacker.CharacterId, struck.Attacker);
        Assert.Equal(victim.Hp, struck.Hp);
        var hpBar = _victimClient.Received<_packet_s_change_info>(PacketType.GameClientChangeInfo).Last();
        Assert.Equal((uint)victim.Hp, hpBar.Hp);

        Assert.True(_server.Get<PkAggressorRegistry>().IsAggressor(attacker.CharacterId, DateTime.UtcNow));
        var assault = Assert.Single(_attackerClient.Received<_packet_s_pk_assault>(PacketType.GameClientPkAssault));
        Assert.Equal((ulong)attacker.CharacterId, assault.Uid);
        Assert.Equal(1, attacker.ToAppear().PkAssault);
    }

    [GameDataFact]
    public async Task A_peaceful_player_cannot_hurt_a_stranger()
    {
        var zone = new Zone(91_002, PvpField);
        var attacker = Enter(zone, _attackerClient, HealthyHp);
        var victim = Enter(zone, _victimClient, HealthyHp);
        await SetProfileAsync(attacker.CharacterId, Peaceful);

        await HitOnceAsync(zone, attacker, victim);

        Assert.Equal(HealthyHp, victim.Hp);
        Assert.Empty(_victimClient.Received<_packet_s_struck>(PacketType.GameClientStruck));
    }

    [GameDataFact]
    public async Task Nobody_fights_on_a_stage_without_pvp()
    {
        var zone = new Zone(91_003, SafeStage);
        var attacker = Enter(zone, _attackerClient, HealthyHp);
        var victim = Enter(zone, _victimClient, HealthyHp);
        await SetProfileAsync(attacker.CharacterId, Carnage);

        await HitOnceAsync(zone, attacker, victim);

        Assert.Equal(HealthyHp, victim.Hp);
    }

    [GameDataFact]
    public async Task Guild_members_are_spared_in_hostile_mode_and_fair_game_in_carnage()
    {
        var zone = new Zone(91_004, PvpField);
        var attacker = Enter(zone, _attackerClient, HealthyHp);
        var victim = Enter(zone, _victimClient, HealthyHp);
        await _server.WithDbAsync(db =>
        {
            db.Set<GuildMember>().AddRange(
                new GuildMember { CharacterId = attacker.CharacterId, GuildId = 77 },
                new GuildMember { CharacterId = victim.CharacterId, GuildId = 77 });

            return db.SaveChangesAsync();
        });

        await SetProfileAsync(attacker.CharacterId, Hostile);
        await HitOnceAsync(zone, attacker, victim);
        Assert.Equal(HealthyHp, victim.Hp);

        await SetProfileAsync(attacker.CharacterId, Carnage);
        await HitUntilAsync(zone, attacker, victim, () => victim.Hp < HealthyHp);
        Assert.True(victim.Hp < HealthyHp);
    }

    [GameDataFact]
    public async Task Duel_opponents_fight_anywhere_and_the_last_hit_ends_the_duel_without_a_death()
    {
        var zone = new Zone(91_005, SafeStage);
        var attacker = Enter(zone, _attackerClient, HealthyHp);
        var victim = Enter(zone, _victimClient, 2);
        _server.Get<DuelRegistry>().Start(attacker.CharacterId, victim.CharacterId, DateTime.UtcNow.AddMinutes(3));

        await HitUntilAsync(zone, attacker, victim, () => victim.Hp < 2);

        Assert.Equal(1, victim.Hp);
        Assert.False(_server.Get<DuelRegistry>().InDuel(attacker.CharacterId));
        var end = Assert.Single(_victimClient.Received<GAME_CLIENT_DUEL_END>(PacketType.GameClientDuelEnd));
        Assert.Equal(attacker.CharacterId, end.WinnerUid);
        Assert.Empty(_victimClient.Received<_packet_game_client_die>(PacketType.GameClientDie));
    }

    [GameDataFact]
    public async Task Killing_an_innocent_player_costs_alignment_and_credits_the_killer()
    {
        var zone = new Zone(91_006, PvpField);
        var attacker = Enter(zone, _attackerClient, HealthyHp);
        var victim = Enter(zone, _victimClient, 1);
        await SetProfileAsync(attacker.CharacterId, Hostile);
        await SetProfileAsync(victim.CharacterId, Peaceful);

        await HitUntilAsync(zone, attacker, victim, () => victim.Hp == 0);

        var die = Assert.Single(_victimClient.Received<_packet_game_client_die>(PacketType.GameClientDie));
        Assert.Equal(EntityTypes.User, die.AttackerType);
        Assert.Equal((ulong)attacker.CharacterId, die.AttackerUid);
        Assert.Equal(attacker.Name, die.AttackerName);

        var rules = _server.Get<PvpRulesRegistry>();
        var expectedPoints = rules.Grade(PvpRulesRegistry.NeutralGrade)!.InnocentKillPoints;
        var killer = await ProfileAsync(attacker.CharacterId);
        Assert.Equal(expectedPoints, killer.AlignmentPoints);
        Assert.Equal(1, killer.DailyKillCount);
        Assert.Equal(1, (await ProfileAsync(victim.CharacterId)).DailyDeathCount);
        Assert.Equal(rules.GradeOf(expectedPoints), attacker.PkGrade);

        var winner = Assert.Single(_attackerClient.Received<_packet_s_pk_winner_result>(PacketType.GameClientPkWinnerResult));
        Assert.Equal((ulong)victim.CharacterId, winner.TargetUid);
        Assert.Single(_victimClient.Received<_packet_s_pk_loser_result>(PacketType.GameClientPkLoserResult));

        var history = await _server.WithDbAsync(db => db.Set<PlayerKillHistory>().AsNoTracking().ToListAsync());
        Assert.Contains(history, entry => entry.CharacterId == attacker.CharacterId && entry.Won && entry.IsAggressor);
        Assert.Contains(history, entry => entry.CharacterId == victim.CharacterId && !entry.Won);
    }

    [GameDataFact]
    public async Task Killing_a_chaotic_player_is_free_and_earns_alignment()
    {
        var zone = new Zone(91_007, PvpField);
        var attacker = Enter(zone, _attackerClient, HealthyHp);
        var victim = Enter(zone, _victimClient, 1);
        var rules = _server.Get<PvpRulesRegistry>();
        var chaotic = rules.Grade(4)!;
        victim.PkGrade = chaotic.Grade;
        await SetProfileAsync(attacker.CharacterId, Lawful);
        await SetProfileAsync(victim.CharacterId, Peaceful, chaotic.PointMax);

        await HitUntilAsync(zone, attacker, victim, () => victim.Hp == 0);

        Assert.Equal(0, victim.Hp);
        Assert.False(_server.Get<PkAggressorRegistry>().IsAggressor(attacker.CharacterId, DateTime.UtcNow));
        var expected = rules.Grade(PvpRulesRegistry.NeutralGrade)!.ChaoticKillPoints;
        Assert.Equal(expected, (await ProfileAsync(attacker.CharacterId)).AlignmentPoints);
    }

    [GameDataFact]
    public async Task Dead_valley_fighters_hit_other_teams_only_and_the_kill_counts_for_the_killer()
    {
        var valley = _server.Get<DeadValleyRulesRegistry>();
        if (valley.Info is null) return;

        var zone = new Zone(91_008, valley.StageId);
        var attacker = Enter(zone, _attackerClient, HealthyHp);
        var victim = Enter(zone, _victimClient, 1);
        var battles = _server.Get<DeadValleyBattleRegistry>();
        await battles.JoinAsync(zone, attacker);
        await battles.JoinAsync(zone, victim);

        var enemies = battles.Fighter(attacker.CharacterId)!.Team != battles.Fighter(victim.CharacterId)!.Team;
        await HitUntilAsync(zone, attacker, victim, () => victim.Hp == 0);

        Assert.Equal(enemies ? 0 : 1, victim.Hp);
        Assert.Equal(enemies ? 1 : 0, battles.Fighter(attacker.CharacterId)!.Kills);
    }

    [GameDataFact]
    public async Task Blows_landing_together_on_a_dying_player_kill_it_once()
    {
        var zone = new Zone(91_009, PvpField);
        var attacker = Enter(zone, _attackerClient, HealthyHp);
        var victim = Enter(zone, _victimClient, 1);
        await SetProfileAsync(attacker.CharacterId, Hostile);
        await SetProfileAsync(victim.CharacterId, Peaceful);

        var blows = Enumerable.Range(0, SimultaneousBlows).Select(_ => Task.Run(() => HitOnceAsync(zone, attacker, victim)));
        await Task.WhenAll(blows);
        await HitUntilAsync(zone, attacker, victim, () => victim.Hp == 0);

        Assert.Single(_victimClient.Received<_packet_game_client_die>(PacketType.GameClientDie));
        Assert.Single(_attackerClient.Received<_packet_s_pk_winner_result>(PacketType.GameClientPkWinnerResult));
        Assert.Equal(1, (await ProfileAsync(victim.CharacterId)).DailyDeathCount);
    }

    [GameDataFact]
    public async Task A_duelist_left_at_one_hp_loses_to_the_next_landed_blow()
    {
        var zone = new Zone(91_010, SafeStage);
        var attacker = Enter(zone, _attackerClient, HealthyHp);
        var victim = Enter(zone, _victimClient, 1);
        var duels = _server.Get<DuelRegistry>();
        duels.Start(attacker.CharacterId, victim.CharacterId, DateTime.UtcNow.AddMinutes(3));

        await HitUntilAsync(zone, attacker, victim, () => !duels.InDuel(attacker.CharacterId));

        Assert.False(duels.InDuel(victim.CharacterId));
        Assert.Equal(1, victim.Hp);
        var end = Assert.Single(_victimClient.Received<GAME_CLIENT_DUEL_END>(PacketType.GameClientDuelEnd));
        Assert.Equal(attacker.CharacterId, end.WinnerUid);
        Assert.Equal(victim.CharacterId, end.LoserUid);
        Assert.Empty(_victimClient.Received<_packet_game_client_die>(PacketType.GameClientDie));
    }

    [GameDataFact]
    public async Task A_lethal_reflect_shows_the_whole_reflected_damage()
    {
        var zone = new Zone(91_011, PvpField);
        var attacker = Enter(zone, _attackerClient, 2);
        var victim = Enter(zone, _victimClient, HealthyHp);
        await SetProfileAsync(attacker.CharacterId, Hostile);
        var reflect = Def(9_004, time: 600, effects: State(BuffEffectId.Reflect, 10_000));
        Put(_server.Get<BuffStateRegistry>().Holder(BuffRegistry.Player(victim.CharacterId)), reflect, now: DateTime.UtcNow);

        await HitUntilAsync(zone, attacker, victim, () => victim.Hp < HealthyHp);

        var blow = HealthyHp - victim.Hp;
        var reflected = _attackerClient.Received<_packet_s_struck>(PacketType.GameClientStruck)
            .Single(packet => packet.Uid == (ulong)attacker.CharacterId);
        Assert.Equal(0, attacker.Hp);
        Assert.True(blow > 2);
        Assert.Equal(blow, reflected.Damage);
    }
}
