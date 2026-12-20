using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Macro;

/// <summary>
/// CLIENT_GAME_TRY_CHANGE_MACRO (60018) -> GAME_CLIENT_TRY_CHANGE_MACRO (1509) {result}. "Macro" is a bot server in the
/// protocol (GAME_MACRO_* / MACRO_LUA_* / MACRO_LOBBY_CREATE_COPY: it takes a character over and plays it by script); the
/// client asks whether its character can be handed to it. The current client neither sends this id nor handles 1509, and
/// it has no message of its own, so it is decoded as the gateway relay's GATEWAY_WORLD_USER_CHANGE_MACRO {uid}.
/// No macro server is part of this topology, so the hand-over is refused (COMMON_CAN_NOT_USE_CONTENTS).
/// The chat macros are a separate, client-local feature with no packets.
/// </summary>
[Packet(PacketType.ClientGameTryChangeMacro)]
public sealed class TryChangeMacroHandler : PacketHandler<GATEWAY_WORLD_USER_CHANGE_MACRO>
{
    public override Task HandleAsync(PacketContext ctx, GATEWAY_WORLD_USER_CHANGE_MACRO req)
    {
        ctx.Log.LogInformation(
            "macro: character {Character} asked for the macro server (uid {Uid}); none is running",
            ctx.Session.CharacterId,
            req.Uid);

        return ctx.SendAsync(
            PacketType.GameClientTryChangeMacro,
            new GAME_CLIENT_TRY_CHANGE_MACRO { Result = (int)PacketError.CommonCanNotUseContents });
    }
}
