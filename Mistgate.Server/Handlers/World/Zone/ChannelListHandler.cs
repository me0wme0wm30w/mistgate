using Mistgate.Domain.Characters;
using Mistgate.Game.Characters;
using Mistgate.Game.World;
using Mistgate.Game.WorldServers;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Zone;

/// <summary>
/// CLIENT_WORLD_CHANNEL_LIST -> WORLD_CLIENT_CHANNEL_LIST: channels of the current stage. Open-world stages run as a
/// single shared zone, so there is one channel (index 1) carrying the zone's player count.
/// </summary>
[Packet(PacketType.ClientWorldChannelList)]
public sealed class ChannelListHandler(WorldService world, CharacterService characters, WorldRegistry worlds)
    : PacketHandler<_packet_client_world_channel_list>
{
    private const int SharedChannelIndex = 1;
    private const int BusyPlayerCount = 30;
    private const int CrowdedPlayerCount = 100;
    private const int StatusNormal = 0;
    private const int StatusBusy = 1;
    private const int StatusCrowded = 2;

    public override async Task HandleAsync(PacketContext ctx, _packet_client_world_channel_list req)
    {
        var reply = new _packet_world_client_channel_list
        {
            UserUid = req.UserUid,
            CurChannelIndex = SharedChannelIndex,
        };

        if (ctx.Session.CharacterId is { } characterId && await characters.FindAsync(characterId) is { } character)
        {
            var playerCount = PlayerCount(characterId, character);
            reply.ChannelInfo.Add(new _channel_info
            {
                ChannelIndex = SharedChannelIndex,
                PartyMemberCount = 0,
                Status = ChannelStatus(playerCount),
            });
        }

        await ctx.SendAsync(PacketType.WorldClientChannelList, reply);
    }

    private int PlayerCount(long characterId, Character character)
    {
        // Prefer the zone the player is actually in; fall back to the zone of the saved location.
        var currentZone = world.Find(characterId) is { } player ? world.ZoneOf(player) : null;
        if (currentZone is not null)
        {
            return currentZone.Players.Count;
        }

        var playWorld = worlds.PlayWorldOf(character.Id, character.WorldId);

        return world.ZoneFor(playWorld, character.Location.StageId).Players.Count;
    }

    private static int ChannelStatus(int playerCount)
    {
        if (playerCount > CrowdedPlayerCount) return StatusCrowded;
        if (playerCount > BusyPlayerCount) return StatusBusy;

        return StatusNormal;
    }
}
