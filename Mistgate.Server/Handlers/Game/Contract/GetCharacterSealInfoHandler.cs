using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Contract;

/// <summary>
/// CLIENT_GAME_GET_CHARACTER_SEAL_INFO -> GAME_CLIENT_GET_CHARACTER_SEAL_INFO: the character's last server transfer
/// (CharacterProfile.LastServerChangeAt, the Wayfarer Travel cooldown the seal UI also respects) and its last NFT seal
/// time. Sealing is refused on this server (CHARACTER_SEAL is not executed), so the seal time is always 0.
/// </summary>
[Packet(PacketType.ClientGameGetCharacterSealInfo)]
public sealed class GetCharacterSealInfoHandler(ProfileService profiles)
    : PacketHandler<CLIENT_GAME_GET_CHARACTER_SEAL_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GET_CHARACTER_SEAL_INFO req)
    {
        var reply = new GAME_CLIENT_GET_CHARACTER_SEAL_INFO();

        if (ctx.Session.CharacterId is { } characterId)
        {
            var profile = await profiles.GetAsync(characterId);
            reply.ServerPrevChangeTime = (ulong)Math.Max(0, profile.LastServerChangeAt);
        }

        await ctx.SendAsync(PacketType.GameClientGetCharacterSealInfo, reply);
    }
}
