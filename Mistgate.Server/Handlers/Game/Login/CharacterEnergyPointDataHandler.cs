using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Login;

/// <summary>CLIENT_GAME_CHARACTER_ENERGY_POINT_DATA -> stored meditation energy.</summary>
[Packet(PacketType.ClientGameCharacterEnergyPointData)]
public sealed class CharacterEnergyPointDataHandler(ProfileService profiles)
    : PacketHandler<_packet_c_character_energy_point_data>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_character_energy_point_data req)
    {
        var reply = new _packet_s_character_energy_point_data();

        if (ctx.Session.CharacterId is { } characterId && await profiles.FindAsync(characterId) is { } profile)
        {
            reply.EnergyPoint = profile.EnergyPoint;
        }

        await ctx.SendAsync(PacketType.GameClientCharacterEnergyPointData, reply);
    }
}
