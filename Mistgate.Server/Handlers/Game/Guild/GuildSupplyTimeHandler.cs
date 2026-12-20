using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Guild;

/// <summary>
/// CLIENT_GAME_GUILD_SUPPLY_TIME (60353) -> no client reply (GAME_CLIENT_GUILD_SUPPLY_TIME is not client-receivable,
/// the client computes the countdown itself). Used as a refresh hook: settles finished development level-ups so supply
/// unlocks are current.
/// </summary>
[Packet(PacketType.ClientGameGuildSupplyTime)]
public sealed class GuildSupplyTimeHandler(GuildService guilds, GuildDevelopService develop)
    : PacketHandler<CLIENT_GAME_GUILD_SUPPLY_TIME>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GUILD_SUPPLY_TIME req)
    {
        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, _))
        {
            return;
        }

        var developments = await develop.AllAsync(guild.Id);
        var changed = develop.Settle(developments);
        if (changed.Count == 0)
        {
            return;
        }

        await guilds.SaveAsync();
        await develop.BroadcastLevelDataAsync(guild, changed.Select(change => change.Dev));
    }
}
