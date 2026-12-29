using Mistgate.Config;
using Mistgate.Game.GuildWars;
using Mistgate.Game.GuildWars.Altars;
using Mistgate.Game.World;
using Mistgate.Game.WorldServers;
using Mistgate.GameData;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.GuildWars;

/// <summary>
/// Dark altar regeneration: a destroyed altar stands again Altar_RegenDay days later at Altar_RegenTime; until then the
/// world sees it protected with the regeneration time and gets no altar battle. An altar that held keeps its battles.
/// </summary>
public sealed class DarkAltarRegenTests : IAsyncLifetime
{
    private const int AltarId = 101;

    private TestServer _server = null!;

    private TestClient _client = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _client = _server.Connect(await _server.CreateCharacterAsync());
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private static CsvRow? Altar => TestServer.Data.Table("DARKALTAR").Find("Altar_Id", AltarId);

    private static long Utc(int year, int month, int day, int hour = 0, int minute = 0)
    {
        return new DateTimeOffset(year, month, day, hour, minute, 0, TimeSpan.Zero).ToUnixTimeSeconds();
    }

    private GuildWarBattle Battle(bool destroyed)
    {
        var worldId = _server.Get<WorldRegistry>().Default.Id;

        return new GuildWarBattle
        {
            Id = 1,
            Kind = GuildWarKind.DarkAltar,
            SiteId = AltarId,
            Round = 1,
            StageId = Altar!.Int("Stage_Id"),
            Zone = new Zone(88_201, Altar.Int("Stage_Id")),
            WorldId = worldId,
            Cycle = 1_700_000_000,
            ObjectiveDestroyed = destroyed,
        };
    }

    private Task SettleAsync(GuildWarBattle battle)
    {
        return _client.RunAsync<DarkAltarWarService>((altars, _) => altars.SettleAsync(battle));
    }

    private async Task<_dark_altar_info> InfoAsync()
    {
        _dark_altar_info info = null!;
        await _client.RunAsync<DarkAltarWarService>(async (altars, _) => info = await altars.InfoAsync(Altar!, 0));

        return info;
    }

    [GameDataFact]
    public void A_destroyed_altar_comes_back_on_the_regeneration_day_and_time()
    {
        if (Altar is not { } altar) return;

        // Altar_RegenDay 28, Altar_RegenTime 21:50: destroyed Thu 2022-07-07 22:30 -> back Thu 2022-08-04 21:50.
        var schedule = new GuildWarSchedule(TestServer.Data, new ServerConfig());

        Assert.Equal(Utc(2022, 8, 4, 21, 50), DarkAltarRegen.At(schedule, altar, Utc(2022, 7, 7, 22, 30)));
    }

    [GameDataFact]
    public async Task A_destroyed_altar_shows_its_regeneration_and_opens_no_battle()
    {
        if (Altar is null) return;

        await SettleAsync(Battle(destroyed: true));

        var info = await InfoAsync();
        Assert.True(info.AltarGenTime > (ulong)DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        Assert.True(info.DarkAltarStatus is GuildWarStatus.DarkAltarProtected or GuildWarStatus.DarkAltarSealed);

        var segment = new GuildWarSegment(GuildWarKind.DarkAltar, AltarId, 1, GuildWarPhase.Battle, 0, 1, 0, 0, 1);
        List<GuildWarBattle> opened = [];
        await _client.RunAsync<DarkAltarWarService>(async (altars, _) => opened = await altars.OpenAsync(segment));

        var worldId = _server.Get<WorldRegistry>().Default.Id;
        Assert.DoesNotContain(opened, battle => battle.WorldId == worldId);
    }

    [GameDataFact]
    public async Task An_altar_that_held_has_no_regeneration()
    {
        if (Altar is null) return;

        await SettleAsync(Battle(destroyed: false));

        Assert.Equal(0ul, (await InfoAsync()).AltarGenTime);
    }
}
