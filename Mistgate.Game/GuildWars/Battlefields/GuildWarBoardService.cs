using Mistgate.Game.Guilds;
using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Game.GuildWars.Battlefields;

/// <summary>
/// The war board: where the own guild's (siege / plunder: own camp's) fighters are on the battlefield, pushed as the
/// tournament, sabuk or siege board notification before the ACK.
/// </summary>
public sealed class GuildWarBoardService(GuildWarRegistry registry, GuildService guilds)
{
    private const uint StatusAlive = 1;
    private const uint StatusDead = 2;

    /// <summary>The battle a character fights in (null = none).</summary>
    public GuildWarBattle? BattleOf(long? characterId)
    {
        return characterId is { } id ? registry.BattleOf(id) : null;
    }

    /// <summary>Push the board of the caller's battle; returns the ACK result (not on the battlefield of <paramref name="kind"/> = error).</summary>
    public async Task<uint> SendAsync(PacketContext ctx, GuildWarKind? kind, int infoReqKind)
    {
        var battle = BattleOf(ctx.Session.CharacterId);
        if (battle is null || (kind is { } wanted && battle.Kind != wanted))
        {
            return (uint)GuildWarErrors.NotBattleField(kind);
        }

        var caller = battle.Users.GetValueOrDefault(ctx.Session.CharacterId!.Value);
        var allies = Allies(battle, caller);

        switch (battle.Kind)
        {
            case GuildWarKind.Tournament:
                var tournamentBoard = await TournamentAsync(battle, caller, allies, infoReqKind);
                await ctx.SendAsync(PacketType.GameClientNtfGuildTournamentBoardInfo, tournamentBoard);
                break;

            case GuildWarKind.Sabuk:
                var sabukBoard = await SabukAsync(battle, allies, infoReqKind);
                await ctx.SendAsync(PacketType.GameClientNtfSabukBoardInfo, sabukBoard);
                break;

            default:
                var campBoard = await CampAsync(battle, allies, infoReqKind);
                await ctx.SendAsync(PacketType.GameClientNtfSiegeBoardInfo, campBoard);
                break;
        }

        return 0;
    }

    /// <summary>Players on the battlefield of the caller's guild, or of its camp in siege and plunder wars.</summary>
    private static List<PlayerEntity> Allies(GuildWarBattle battle, GuildWarUserScore? caller)
    {
        var sidesByCamp = battle.Kind is GuildWarKind.Siege or GuildWarKind.Plunder;

        return battle.Zone.Players.Values
            .Where(player => battle.Users.TryGetValue(player.CharacterId, out var user)
                && (user.GuildId == caller?.GuildId || (sidesByCamp && user.Camp == caller?.Camp)))
            .ToList();
    }

    private async Task<bool> IsMasterAsync(long guildId, long characterId)
    {
        var guild = await guilds.FindAsync(guildId);

        return guild?.MasterId == characterId;
    }

    private static uint StatusOf(PlayerEntity player) => player.Hp > 0 ? StatusAlive : StatusDead;

    private async Task<GAME_CLIENT_NTF_GUILD_TOURNAMENT_BOARD_INFO> TournamentAsync(
        GuildWarBattle battle,
        GuildWarUserScore? caller,
        List<PlayerEntity> allies,
        int infoReqKind)
    {
        var guildId = caller?.GuildId ?? 0;
        var board = new GAME_CLIENT_NTF_GUILD_TOURNAMENT_BOARD_INFO
        {
            InfoReqKind = infoReqKind,
            SkillPoint = battle.TacticPoints.GetValueOrDefault(guildId),
        };

        foreach (var player in allies)
        {
            board.UserViewInfoList.Add(new _guild_tournament_board_user_view_info
            {
                UserUid = (ulong)player.CharacterId,
                GuildUid = (ulong)guildId,
                IsGuildMaster = await IsMasterAsync(guildId, player.CharacterId),
                UserStatus = StatusOf(player),
                CurPos = player.Position,
            });
        }

        var guildSkillUses = battle.SkillUsedAt.Where(entry => entry.Key.Guild == guildId);
        foreach (var ((_, skill), usedAt) in guildSkillUses)
        {
            board.SkillInfoList.Add(new _guild_tournament_board_skill_info
            {
                GuildTournamentSkillTid = skill,
                UseTime = (ulong)usedAt,
            });
        }

        return board;
    }

    private async Task<GAME_CLIENT_NTF_SABUK_BOARD_INFO> SabukAsync(
        GuildWarBattle battle,
        List<PlayerEntity> allies,
        int infoReqKind)
    {
        var board = new GAME_CLIENT_NTF_SABUK_BOARD_INFO { InfoReqKind = infoReqKind };

        foreach (var player in allies)
        {
            var guildId = battle.Users[player.CharacterId].GuildId;

            board.UserViewInfoList.Add(new _sabuk_board_user_view_info
            {
                UserUid = (ulong)player.CharacterId,
                GuildUid = (ulong)guildId,
                IsGuildMaster = await IsMasterAsync(guildId, player.CharacterId),
                UserStatus = StatusOf(player),
                CurPos = player.Position,
            });
        }

        return board;
    }

    private async Task<GAME_CLIENT_NTF_SIEGE_BOARD_INFO> CampAsync(
        GuildWarBattle battle,
        List<PlayerEntity> allies,
        int infoReqKind)
    {
        var board = new GAME_CLIENT_NTF_SIEGE_BOARD_INFO
        {
            InfoReqKind = infoReqKind,
            TeamUserCountInfo = new _siege_board_team_user_count_info
            {
                DefenseUserTotalCount = CampPlayerCount(battle, GuildWarRules.CampDefense),
                OffenseUserTotalCount = CampPlayerCount(battle, GuildWarRules.CampOffense),
            },
        };

        foreach (var player in allies)
        {
            var user = battle.Users[player.CharacterId];

            board.UserViewInfoList.Add(new _guild_war_board_user_view_info
            {
                UserUid = (ulong)player.CharacterId,
                GuildUid = (ulong)user.GuildId,
                IsGuildMaster = await IsMasterAsync(user.GuildId, player.CharacterId),
                UserStatus = StatusOf(player),
                CurPos = player.Position,
                GuildCampKind = user.Camp,
            });
        }

        return board;
    }

    private static uint CampPlayerCount(GuildWarBattle battle, int camp)
    {
        var count = battle.Zone.Players.Values.Count(player =>
            battle.Users.TryGetValue(player.CharacterId, out var user) && user.Camp == camp);

        return (uint)count;
    }
}
