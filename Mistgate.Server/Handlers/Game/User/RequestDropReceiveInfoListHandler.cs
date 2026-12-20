using Mistgate.Game.Rewards;
using Mistgate.Game.World;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.User;

/// <summary>
/// CLIENT_GAME_REQUEST_DROP_RECEIVE_INFO_LIST -> GAME_CLIENT_DROP_RECEIVE_INFO_LIST: the currencies, items and EXP the
/// character has received from kills in its current zone, with the zone's stage type.
/// </summary>
[Packet(PacketType.ClientGameRequestDropReceiveInfoList)]
public sealed class RequestDropReceiveInfoListHandler(WorldService world, ZoneLootRegistry received, GameTables data)
    : PacketHandler<CLIENT_GAME_REQUEST_DROP_RECEIVE_INFO_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_REQUEST_DROP_RECEIVE_INFO_LIST req)
    {
        var reply = new GAME_CLIENT_DROP_RECEIVE_INFO_LIST();

        if (ctx.Session.CharacterId is { } characterId && world.Find(characterId) is { } me)
        {
            reply.CostReceiveInfo.AddRange(received.Costs(characterId, me.ZoneUid));
            reply.ItemReceiveInfo.AddRange(received.Items(characterId, me.ZoneUid));
            reply.ReceiveExp = (ulong)Math.Max(0, received.Exp(characterId, me.ZoneUid));

            if (data.Stages.TryGetValue(me.StageId, out var stage) && uint.TryParse(stage.StageType, out var stageType))
            {
                reply.StageType = stageType;
            }
        }

        await ctx.SendAsync(PacketType.GameClientDropReceiveInfoList, reply);
    }
}
