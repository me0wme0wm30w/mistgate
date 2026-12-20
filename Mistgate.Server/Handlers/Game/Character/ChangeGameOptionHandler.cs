using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Character;

/// <summary>CLIENT_GAME_CHANGE_GAME_OPTION -> persisted, echoed back in GAME_CLIENT_CHANGE_GAME_OPTION.</summary>
[Packet(PacketType.ClientGameChangeGameOption)]
public sealed class ChangeGameOptionHandler(CharacterService characters) : PacketHandler<CLIENT_GAME_CHANGE_GAME_OPTION>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHANGE_GAME_OPTION req)
    {
        if (ctx.Session.CharacterId is { } characterId)
        {
            await characters.SetOptionAsync(characterId, req.OptionType, req.Value);
        }

        await ctx.SendAsync(new GAME_CLIENT_CHANGE_GAME_OPTION
        {
            Result = 0,
            OptionType = req.OptionType,
            Value = req.Value,
        });
    }
}
