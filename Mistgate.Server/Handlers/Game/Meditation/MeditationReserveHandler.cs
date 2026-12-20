using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Meditation;

/// <summary>
/// CLIENT_GAME_MEDITATION_RESERVE {uid}: a seat in a group meditation spot (answered with GAME_CLIENT_MEDITATION_RESERVE
/// {groupId, slotId}, then MEDITATION_ADD_ENERGYPOINT ticks and MEDITATION_END). The client neither sends this
/// request nor handles any of those replies: meditation is played at the energy spots of the field, a cast on the spot
/// object that grants Energy (GatherService). Nothing is reserved, so the request is only logged.
/// </summary>
[Packet(PacketType.ClientGameMeditationReserve)]
public sealed class MeditationReserveHandler : PacketHandler<_packet_c_meditation_reserve>
{
    public override Task HandleAsync(PacketContext ctx, _packet_c_meditation_reserve req)
    {
        ctx.Log.LogInformation("meditation reserved by character {Id}", ctx.Session.CharacterId);

        return Task.CompletedTask;
    }
}
