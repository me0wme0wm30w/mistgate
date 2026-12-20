using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Character;

/// <summary>CLIENT_GAME_GAME_OPTION_LIST -> GAME_CLIENT_GAME_OPTION_LIST (saved client options).</summary>
[Packet(PacketType.ClientGameGameOptionList)]
public sealed class GameOptionListHandler(CharacterService characters) : PacketHandler<CLIENT_GAME_GAME_OPTION_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GAME_OPTION_LIST req)
    {
        var character = await Current.LoadAsync(ctx, characters);

        var reply = new GAME_CLIENT_GAME_OPTION_LIST();
        if (character is not null)
        {
            reply.GameOptionList.AddRange(character.Options.Select(option => new _game_option_info
            {
                OptionType = option.OptionType,
                Value = option.Value,
            }));
        }

        await ctx.SendAsync(reply);
    }
}
