using Mistgate.Game.Force;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Login;

/// <summary>CLIENT_GAME_CHARACTER_FORCE_BLOOD_DATA -> blood slot levels of every force panel.</summary>
[Packet(PacketType.ClientGameCharacterForceBloodData)]
public sealed class CharacterForceBloodDataHandler(ForceService forces)
    : PacketHandler<CLIENT_GAME_CHARACTER_FORCE_BLOOD_DATA>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_FORCE_BLOOD_DATA req)
    {
        var reply = new GAME_CLIENT_CHARACTER_FORCE_BLOOD_DATA();

        if (ctx.Session.CharacterId is { } characterId)
        {
            var bloods = await forces.BloodsAsync(characterId);
            reply.ForceBloodInfoList.AddRange(bloods.Select(ForceService.View));
        }

        await ctx.SendAsync(PacketType.GameClientCharacterForceBloodData, reply);
    }
}
