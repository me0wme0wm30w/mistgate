using Microsoft.Extensions.Logging;
using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.GuildWars.Battlefields;
using Mistgate.Game.World;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.GuildWars.Tournament;

/// <summary>
/// Tournament territories (GUILD_TOURNAMENT_TERRITORY): taken by holding them alone (Territory_SearchRange / MaxPoint /
/// AddPoint, a contested point falls back first) or by killing their monster; GetScoreId once, KeepScoreId per second held.
/// </summary>
internal sealed class TournamentTerritories(GuildTournamentEntryService entries, ILogger log)
{
    /// <summary>Capture range used when a presence territory has no search range of its own.</summary>
    private const float MinTriggerRange = 500;

    private const int DefaultTerritoryMaxPoint = 10;

    public GuildWarObjective Create(GuildWarBattle battle, CsvRow row)
    {
        var location = GuildWarSpots.Xyz(row["BossKill_Trigger_Location"]);
        if (GuildWarSpots.IsZero(location))
        {
            location = GuildWarSpots.Xyz(row["TerritoryLocation"]);
        }

        var monsterId = row.Int("TerritoryMonsterId");
        var maxPoint = row.Int("Territory_MaxPoint");

        return new GuildWarObjective
        {
            Role = GuildWarObjectiveRole.Territory,
            Tid = row.Int("TerritoryId"),
            MonsterId = monsterId,
            Spawn = GuildWarSpots.Point(battle.StageId, monsterId, location[0], location[1], location[2]),
            Range = monsterId > 0 ? 0 : CaptureRange(row),
            MaxPoint = maxPoint > 0 ? maxPoint : DefaultTerritoryMaxPoint,
            AddPoint = Math.Max(1, row.Int("Territory_AddPoint")),
            GetScore = entries.ScoreValue(row.Int("GetScoreId")),
            KeepScore = entries.ScoreValue(row.Int("KeepScoreId")),
        };
    }

    private static float CaptureRange(CsvRow row)
    {
        var searchRange = row.Float("Territory_SearchRange");

        return searchRange > 0 ? searchRange : Math.Max(MinTriggerRange, row.Float("BossKill_Trigger_Range"));
    }
    /// <summary>
    /// Presence capture (one guild alone in range gains AddPoint per second) and per-second holding score.
    /// </summary>
    public async Task HoldAsync(GuildWarBattle battle)
    {
        var fighters = battle.Zone.Players.Values
            .Where(player => player.Hp > 0
                && battle.Users.TryGetValue(player.CharacterId, out var user)
                && user.GuildId != 0)
            .Select(player => (Player: player, Guild: battle.Users[player.CharacterId].GuildId))
            .ToList();

        var territories = battle.Objectives
            .Where(objective => objective.Role == GuildWarObjectiveRole.Territory)
            .ToList();

        foreach (var territory in territories)
        {
            if (territory.Range > 0)
            {
                await ProgressPresenceCaptureAsync(battle, territory, fighters);
            }

            if (territory.OwnerGuildId != 0 && territory.KeepScore > 0)
            {
                battle.AddScore(territory.OwnerGuildId, territory.KeepScore);
            }
        }
    }

    private async Task ProgressPresenceCaptureAsync(
        GuildWarBattle battle,
        GuildWarObjective territory,
        List<(PlayerEntity Player, long Guild)> fighters)
    {
        var center = new _vector3 { X = territory.Spawn.X, Y = territory.Spawn.Y, Z = territory.Spawn.Z };

        var presentGuilds = fighters
            .Where(fighter => MonsterAiRegistry.Dist(fighter.Player.Position, center) <= territory.Range)
            .Select(fighter => fighter.Guild)
            .Distinct()
            .ToList();

        if (presentGuilds.Count != 1 || presentGuilds[0] == territory.OwnerGuildId)
        {
            return;
        }

        var guildId = presentGuilds[0];
        if (!Progress(territory, guildId))
        {
            return;
        }

        var capturers = fighters
            .Where(fighter => fighter.Guild == guildId)
            .Select(fighter => fighter.Player);

        await CaptureAsync(battle, territory, guildId, capturers);
    }

    /// <summary>
    /// One second of capture progress for <paramref name="guildId"/>; true when the territory is taken.
    /// </summary>
    private static bool Progress(GuildWarObjective territory, long guildId)
    {
        // Another guild's progress has to drain to zero before this guild can start filling it.
        if (territory.PointGuildId != guildId && territory.Point > 0)
        {
            territory.Point = Math.Max(0, territory.Point - territory.AddPoint);
        }
        else
        {
            territory.PointGuildId = guildId;
            territory.Point += territory.AddPoint;
        }

        return territory.Point >= territory.MaxPoint;
    }

    public async Task CaptureAsync(
        GuildWarBattle battle,
        GuildWarObjective territory,
        long guildId,
        IEnumerable<PlayerEntity> capturers)
    {
        territory.OwnerGuildId = guildId;
        territory.OwnedSince = UnixTime.Now;
        territory.Point = 0;
        territory.PointGuildId = 0;

        battle.AddScore(guildId, territory.GetScore);

        foreach (var player in capturers)
        {
            var user = battle.User(player.CharacterId, player.Name, guildId, player.ClassId);
            user.Add(0, (uint)territory.GetScore, 0, UnixTime.Now);
        }

        var notice = new GAME_CLIENT_NTF_GUILD_TOURNAMENT_TERRITORY_INFO
        {
            GuildTournamentTerritoryInfo = new _guild_tournament_territory_info { TerritoryTid = territory.Tid },
        };

        await battle.Zone.SendAllAsync(PacketType.GameClientNtfGuildTournamentTerritoryInfo, notice);
        await SendGuildPointAsync(battle, guildId);

        log.LogInformation(
            "tournament: battle {Id} territory {Tid} taken by guild {Guild} (+{Score})",
            battle.Id,
            territory.Tid,
            guildId,
            territory.GetScore);
    }
    public static Task SendGuildPointAsync(GuildWarBattle battle, long guildId)
    {
        var notice = new GAME_CLIENT_NTF_GUILD_TOURNAMENT_GUILD_POINT_ADD
        {
            GuildUid = (ulong)guildId,
            GuildPoint = (int)battle.GuildScore.GetValueOrDefault(guildId),
        };

        return battle.Zone.SendAllAsync(PacketType.GameClientNtfGuildTournamentGuildPointAdd, notice);
    }
}
