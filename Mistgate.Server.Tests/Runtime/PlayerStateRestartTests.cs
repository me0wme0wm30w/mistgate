using Mistgate.Game.Chatting;
using Mistgate.Game.Costs;
using Mistgate.Game.Objects;
using Mistgate.Game.PlayerKill;
using Mistgate.Game.Rewards;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Runtime;

/// <summary>
/// What players hold in the server's memory survives a restart: drops on the ground, pickup counts, aggressor marks,
/// the "received in this area" record, item cooldowns and the clan chat backlog. What expired meanwhile is gone.
/// </summary>
public sealed class PlayerStateRestartTests : IAsyncLifetime
{
    private const int FieldStage = 101003010;

    private TestServer _server = null!;

    private TestServer? _restarted;

    public async Task InitializeAsync() => _server = await TestServer.StartAsync();

    public async Task DisposeAsync()
    {
        if (_restarted is not null)
        {
            await _restarted.DisposeAsync();
        }

        await _server.DisposeAsync();
    }

    private int DropObjectId => TestServer.Data.Table("PK_STEAL").Rows
        .Select(row => row.Int("DropItemGenObject"))
        .First(objectId => _server.Get<WorldObjectRegistry>().Def(objectId) is not null);

    [GameDataFact]
    public async Task A_death_drop_lies_at_the_same_spot_with_the_same_goods_and_owner()
    {
        var now = DateTime.UtcNow;
        var zone = _server.Get<WorldService>().ZoneFor(FieldStage);
        var drop = new DeathDrop(5, now.AddMinutes(1), now.AddMinutes(10), [(MoneyId.Copper, 1000)]);
        var expired = new DeathDrop(6, now, now.AddMilliseconds(-1), [(MoneyId.Copper, 1)]);
        _server.Get<WorldObjectRegistry>().PlaceDrop(zone, DropObjectId, new _vector3 { X = 10, Y = 20, Z = 30 }, drop);
        _server.Get<WorldObjectRegistry>().PlaceDrop(zone, DropObjectId, new _vector3 { X = 1, Y = 2, Z = 3 }, expired);

        _restarted = await _server.SaveAndRestartAsync();

        var restoredZone = _restarted.Get<WorldService>().ZoneFor(FieldStage);
        var restored = Assert.Single(restoredZone.Objects.Values.OfType<WorldObject>(), placed => placed.Drop is not null);
        Assert.Equal(5, restored.Drop!.OwnerId);
        Assert.Equal(drop.ProtectedUntil, restored.Drop.ProtectedUntil);
        Assert.Equal([(MoneyId.Copper, 1000L)], restored.Drop.Goods);
        Assert.Equal(20, restored.Position.Y);
    }

    [GameDataFact]
    public async Task Pickup_counts_keep_their_window()
    {
        var now = DateTime.UtcNow;
        var drop = new DeathDrop(5, now.AddSeconds(-1), now.AddMinutes(10), [(MoneyId.Copper, 1000)]);
        _server.Get<DeathDropRegistry>().Claim(9, drop, now);
        _server.Get<DeathDropRegistry>().Claim(9, drop, now);

        _restarted = await _server.SaveAndRestartAsync();

        Assert.Equal(2, _restarted.Get<DeathDropRegistry>().PickupsOf(9, DateTime.UtcNow));
    }

    [GameDataFact]
    public async Task An_aggressor_stays_marked_until_its_mark_ends()
    {
        var until = _server.Get<PkAggressorRegistry>().Mark(1, 2, DateTime.UtcNow);

        _restarted = await _server.SaveAndRestartAsync();

        var aggressors = _restarted.Get<PkAggressorRegistry>();
        Assert.Equal(until, aggressors.Until(1, DateTime.UtcNow));
        Assert.True(aggressors.Aggressed(1, 2, DateTime.UtcNow));
        Assert.False(aggressors.IsAggressor(1, until.AddSeconds(1)));
    }

    [GameDataFact]
    public async Task The_area_loot_record_is_kept_for_its_zone()
    {
        var bag = new RewardBag();
        bag.Granted.Add(new _simple_item_info { Itemindex = 3001, Itemcount = 4 });
        _server.Get<ZoneLootRegistry>().AddLoot(8, FieldStage, bag);
        _server.Get<ZoneLootRegistry>().AddExp(8, FieldStage, 750);

        _restarted = await _server.SaveAndRestartAsync();

        var loot = _restarted.Get<ZoneLootRegistry>();
        Assert.Equal(750, loot.Exp(8, FieldStage));
        Assert.Equal(4, loot.Items(8, FieldStage).Single(item => item.Itemindex == 3001).Itemcount);
        Assert.Empty(loot.Items(8, FieldStage + 1));
    }

    [GameDataFact]
    public async Task Running_item_cooldowns_keep_their_end()
    {
        var useKey = ItemCooldownRegistry.UseKey(40);
        var subKey = ItemCooldownRegistry.SubKey(2, 3);
        _server.Get<ItemCooldownRegistry>().Start(4, useKey, TimeSpan.FromMinutes(5));
        _server.Get<ItemCooldownRegistry>().Start(4, subKey, TimeSpan.FromMinutes(2));
        var end = _server.Get<ItemCooldownRegistry>().EndOf(4, useKey);

        _restarted = await _server.SaveAndRestartAsync();

        var cooldowns = _restarted.Get<ItemCooldownRegistry>();
        Assert.Equal(end, cooldowns.EndOf(4, useKey));
        Assert.Equal((2, 3), cooldowns.SubCooldowns(4).Select(cooldown => (cooldown.MainType, cooldown.SubType)).Single());
    }

    [GameDataFact]
    public async Task The_clan_chat_backlog_is_kept()
    {
        var header = new _chatting_header { Uid = 3, Name = "Speaker" };
        _server.Get<GuildChatBacklogRegistry>().Add(55, header, "hello", 1);
        _server.Get<GuildChatBacklogRegistry>().Add(55, header, "again", 1);

        _restarted = await _server.SaveAndRestartAsync();

        var backlog = _restarted.Get<GuildChatBacklogRegistry>().Of(55);
        Assert.Equal(["hello", "again"], backlog.Select(message => message.Msg));
        Assert.Equal("Speaker", backlog[0].ChatHeader.Name);
    }
}
