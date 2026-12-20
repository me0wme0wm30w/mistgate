using Mistgate.Game.World;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Zone;

/// <summary>
/// CLIENT_GAME_CHANNEL_MOVE {user_uid, channel_index} (message _packet_client_game_channel_move; the current client
/// never
/// sends it) -> GAME_CLIENT_CHANNEL_MOVE_FAIL {user_uid, error_id} on failure. Every stage runs as one shared zone
/// here,
/// which WORLD_CLIENT_CHANNEL_LIST reports as channel 1; so a stage without channels (STAGE.ChannelId 0) answers
/// ZONE_NOT_CHANNEL_ZONE, channel 1 answers ZONE_MOVE_TO_SAME_CHANNEL and any other index ZONE_REMOVE_ZONE (no such
/// zone).
/// </summary>
[Packet(PacketType.ClientGameChannelMove)]
public sealed class ChannelMoveHandler(WorldService world, GameTables data)
    : PacketHandler<_packet_client_game_channel_move>
{
    /// <summary>The only channel of a stage (see ChannelListHandler).</summary>
    public const int CurrentChannel = 1;

    public override async Task HandleAsync(PacketContext ctx, _packet_client_game_channel_move req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var error = MoveError(characterId, req.ChannelIndex);

        var reply = new _packet_game_client_channel_move_fail { UserUid = (ulong)characterId, ErrorId = (int)error };
        await ctx.SendAsync(PacketType.GameClientChannelMoveFail, reply);
    }

    private PacketError MoveError(long characterId, int channelIndex)
    {
        if (world.Find(characterId) is not { } me)
        {
            return PacketError.CommonNotExistsCharacter;
        }

        if (!data.Stages.TryGetValue(me.StageId, out var stage) || stage.ChannelId == 0)
        {
            return PacketError.ZoneNotChannelZone;
        }

        return channelIndex == CurrentChannel ? PacketError.ZoneMoveToSameChannel : PacketError.ZoneRemoveZone;
    }
}
