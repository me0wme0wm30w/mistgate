using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Awaken;

/// <summary>
/// CLIENT_GAME_UPDATE_AWAKEN: open the next awaken grade. There is no awaken table in this build; one grade opens per
/// <see cref="LevelsPerGrade"/> character levels -> GAME_CLIENT_UPDATE_AWAKEN {open_awaken_grade}.
/// </summary>
[Packet(PacketType.ClientGameUpdateAwaken)]
public sealed class UpdateAwakenHandler(ItemOpsService itemOps, GrowthService growth)
    : PacketHandler<_packet_c_update_awaken>
{
    public const int LevelsPerGrade = 10;

    public override async Task HandleAsync(PacketContext ctx, _packet_c_update_awaken req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var character = await itemOps.CharacterAsync(characterId);
        var awaken = await growth.GetAsync(characterId, GrowthKind.Awaken, 0);

        int allowedGrade = (character?.Level ?? 0) / LevelsPerGrade;
        if (awaken.Grade < allowedGrade)
        {
            awaken.Grade++;
        }

        await growth.SaveAsync();

        var reply = new _packet_s_update_awaken { OpenAwakenGrade = awaken.Grade };
        await ctx.SendAsync(PacketType.GameClientUpdateAwaken, reply);
    }
}
