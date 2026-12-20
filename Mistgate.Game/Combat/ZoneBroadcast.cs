using Google.Protobuf;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.Combat;

/// <summary>Zone sends for monster events (AOI filtered) and single-player sends.</summary>
public static class ZoneBroadcast
{
    /// <summary>
    /// Zone broadcast through the area of interest: packets about an entity (APPEAR_NPC, SYNCNPC, ATTACK_NPC, STRUCK,
    /// DISAPPEAR_ENTITY...) only reach the players whose 3x3 sectors contain it; see <see cref="AoiVisibility.SendAboutAsync"/>.
    /// </summary>
    public static Task SendAllAsync(this Zone zone, PacketType id, IMessage message) =>
        AoiVisibility.SendAboutAsync(zone, id, message);

    public static async Task SendToAsync(this PlayerEntity player, PacketType id, IMessage message)
    {
        try
        {
            await player.Session.SendAsync((ushort)id, message.ToByteArray());
        }
        catch
        {
            // a closed or failing session is not the sender's problem; the disconnect path cleans it up
        }
    }
}
