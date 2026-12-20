using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Login;

/// <summary>CLIENT_GAME_CHARACTER_POTENTIAL_DATA -> potential node levels (GrowthKind.Potential).</summary>
[Packet(PacketType.ClientGameCharacterPotentialData)]
public sealed class CharacterPotentialDataHandler(GrowthService growth)
    : PacketHandler<CLIENT_GAME_CHARACTER_POTENTIAL_DATA>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_POTENTIAL_DATA req)
    {
        var reply = new GAME_CLIENT_CHARACTER_POTENTIAL_DATA();

        if (ctx.Session.CharacterId is { } characterId)
        {
            var nodes = await growth.ListAsync(characterId, GrowthKind.Potential);

            reply.PotentialList.AddRange(nodes
                .Where(node => node.Level > 0)
                .Select(node => new _potential_info { Id = (uint)node.Key, Level = node.Level }));
        }

        await ctx.SendAsync(PacketType.GameClientCharacterPotentialData, reply);
    }
}
