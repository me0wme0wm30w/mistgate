using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.CharacterInfo;

/// <summary>
/// CLIENT_WORLD_OTHER_CHARACTER_INFO -> WORLD_CLIENT_OTHER_CHARACTER_INFO: inspect any character of the world.
/// </summary>
[Packet(PacketType.ClientWorldOtherCharacterInfo)]
public sealed class OtherCharacterInfoHandler(CharacterViewService views)
    : PacketHandler<CLIENT_WORLD_OTHER_CHARACTER_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_OTHER_CHARACTER_INFO req)
    {
        var viewerId = ctx.Session.CharacterId ?? 0;
        var info = await views.OtherInfoAsync((long)req.TargetUid, viewerId);

        await ctx.SendAsync(PacketType.WorldClientOtherCharacterInfo, info);
    }
}
