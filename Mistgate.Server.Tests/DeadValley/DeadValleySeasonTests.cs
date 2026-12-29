using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Content;
using Mistgate.Domain.Mail;
using Mistgate.Game.DeadValley;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.DeadValley;

/// <summary>
/// Dead Valley seasons on the real SEASON_SCHEDULER row: the weekly season bounds, the reward hour, the season ranking
/// (shared ranks), and the season-end mail paid once per character, only once the reward time has come.
/// </summary>
public sealed class DeadValleySeasonTests : IAsyncLifetime
{
    private static readonly DateTime FirstSeasonStart = new(2024, 2, 26, 0, 0, 0, DateTimeKind.Utc);

    private TestServer _server = null!;

    private bool _populated;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _populated = _server.Get<DeadValleySeasonRegistry>().Schedule is not null;
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private static long Unix(DateTime time) => new DateTimeOffset(time, TimeSpan.Zero).ToUnixTimeSeconds();

    private Task ScoreAsync(long characterId, int season, long score)
    {
        return _server.WithDbAsync(async db =>
        {
            db.Set<ContentProgress>().Add(new ContentProgress
            {
                CharacterId = characterId,
                Kind = ContentKinds.DeadValley,
                Key = season,
                Value = score,
            });
            await db.SaveChangesAsync();
        });
    }

    private Task<List<MailMessage>> MailsAsync(long characterId)
    {
        return _server.WithDbAsync(db => db.Set<MailMessage>()
            .Include(mail => mail.Attachments)
            .Where(mail => mail.ReceiverId == characterId)
            .ToListAsync());
    }

    [GameDataFact]
    public void Seasons_follow_each_other_every_week_from_the_schedule_start()
    {
        if (!_populated) return;

        var seasons = _server.Get<DeadValleySeasonRegistry>();

        Assert.Equal(1, seasons.Current(FirstSeasonStart).Id);
        Assert.Equal(1, seasons.Current(FirstSeasonStart.AddDays(7).AddSeconds(-1)).Id);
        Assert.Equal(2, seasons.Current(FirstSeasonStart.AddDays(7)).Id);
        Assert.Equal(Unix(FirstSeasonStart.AddDays(7)), seasons.ById(2).Start);
        Assert.Equal(Unix(FirstSeasonStart.AddDays(14)) - 1, seasons.ById(2).End);

        var rewardHour = seasons.Schedule!.Int("SeasonRewardTimeUTC");
        Assert.Equal(Unix(FirstSeasonStart.AddDays(7).AddHours(rewardHour)), seasons.RewardTime(seasons.ById(1)));
    }

    [GameDataFact]
    public void Equal_season_scores_share_a_rank()
    {
        var ranked = DeadValleySeasonRewardService.Rank([(1, 100), (2, 300), (3, 100), (4, 50)]);

        Assert.Equal([(2L, 300L, 1), (1L, 100L, 2), (3L, 100L, 2), (4L, 50L, 4)], ranked);
    }

    [GameDataFact]
    public async Task A_season_is_mailed_its_ranking_rewards_once()
    {
        if (!_populated) return;

        var best = await _server.CreateCharacterAsync();
        var second = await _server.CreateCharacterAsync();
        await ScoreAsync(best, 5, 900);
        await ScoreAsync(second, 5, 400);

        int mailed = 0, again = 0;
        await _server.Connect(best).RunAsync<DeadValleySeasonRewardService>(async (payer, _) =>
        {
            mailed = await payer.PayAsync(5);
            again = await payer.PayAsync(5);
        });

        Assert.Equal((2, 0), (mailed, again));

        var mail = Assert.Single(await MailsAsync(best));
        var expected = await RewardItemsAsync(best, 1);
        var attached = mail.Attachments.Select(attachment => (attachment.Index, (int)attachment.Count)).Order().ToList();
        Assert.Equal(expected, attached);
        Assert.Single(await MailsAsync(second));

        var record = await _server.WithDbAsync(db => db.Set<ContentProgress>()
            .SingleAsync(row => row.CharacterId == second && row.Kind == ContentKinds.DeadValleySeasonReward && row.Key == 5));
        Assert.Equal((2, 400), (record.Value, record.Value2));
    }

    [GameDataFact]
    public async Task The_season_end_check_pays_ended_seasons_once_their_reward_time_has_come()
    {
        if (!_populated) return;

        var seasons = _server.Get<DeadValleySeasonRegistry>();
        var player = await _server.CreateCharacterAsync();
        await ScoreAsync(player, 3, 500);
        await ScoreAsync(player, 4, 700);

        var seasonFourStart = DateTimeOffset.FromUnixTimeSeconds(seasons.ById(4).Start).UtcDateTime;

        await seasons.TickAsync(seasonFourStart);
        Assert.Empty(await MailsAsync(player));

        await seasons.TickAsync(DateTimeOffset.FromUnixTimeSeconds(seasons.RewardTime(seasons.ById(3))).UtcDateTime);
        Assert.Single(await MailsAsync(player));

        await seasons.TickAsync(DateTimeOffset.FromUnixTimeSeconds(seasons.RewardTime(seasons.ById(3)) + 60).UtcDateTime);
        Assert.Single(await MailsAsync(player));
    }

    private async Task<List<(int, int)>> RewardItemsAsync(long characterId, int rank)
    {
        var items = new List<(int, int)>();
        await _server.Connect(characterId).RunAsync<DeadValleySeasonRewardService>((payer, _) =>
        {
            var (rowItems, _) = DeadValleySeasonRewardService.Goods(payer.RewardRow(rank)!);
            items.AddRange(rowItems.Select(item => (item.ItemIndex, item.Count)).Order());

            return Task.CompletedTask;
        });

        return items;
    }
}
