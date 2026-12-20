using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.CharacterInfo;

/// <summary>
/// CLIENT_GAME_AROUND_OTHER_CHARACTER_INFO {target_uid}: inspect a nearby player -> WORLD_CLIENT_OTHER_CHARACTER_INFO.
/// </summary>
[Packet(PacketType.ClientGameAroundOtherCharacterInfo)]
public sealed class AroundOtherCharacterInfoHandler(CharacterViewService views)
    : PacketHandler<CLIENT_GAME_AROUND_OTHER_CHARACTER_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_AROUND_OTHER_CHARACTER_INFO req)
    {
        var info = await views.OtherInfoAsync((long)req.TargetUid, ctx.Session.CharacterId ?? 0);

        await ctx.SendAsync(PacketType.WorldClientOtherCharacterInfo, info);
    }
}
