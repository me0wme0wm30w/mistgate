using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Macro;

/// <summary>
/// CLIENT_GAME_USER_CHANGE_MACRO (60019): the hand-over of the character to the macro (bot) server after a successful
/// TRY_CHANGE_MACRO; officially relayed as GATEWAY_WORLD_USER_CHANGE_MACRO {uid} -> GAME_MACRO_USER_CHANGE_MACRO. Same
/// payload as the relay (no message of its own; the current client never sends it). Without a macro server the hand-over
/// cannot happen, so the session keeps the character and gets the refusal on GAME_CLIENT_TRY_CHANGE_MACRO (the only macro
/// reply id).
/// </summary>
[Packet(PacketType.ClientGameUserChangeMacro)]
public sealed class UserChangeMacroHandler : PacketHandler<GATEWAY_WORLD_USER_CHANGE_MACRO>
{
    public override Task HandleAsync(PacketContext ctx, GATEWAY_WORLD_USER_CHANGE_MACRO req)
    {
        ctx.Log.LogInformation(
            "macro: character {Character} hand-over to the macro server refused (uid {Uid})",
            ctx.Session.CharacterId,
            req.Uid);

        return ctx.SendAsync(
            PacketType.GameClientTryChangeMacro,
            new GAME_CLIENT_TRY_CHANGE_MACRO { Result = (int)PacketError.CommonCanNotUseContents });
    }
}
