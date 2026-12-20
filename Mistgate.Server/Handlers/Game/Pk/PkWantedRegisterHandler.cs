using Mistgate.Game.PlayerKill;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Pk;

/// <summary>
/// CLIENT_GAME_PK_WANTED_REGISTER -> GAME_CLIENT_PK_WANTED_REGISTER: put a bounty on a character (prize and registration
/// cost paid up front; the target and the players around it see it wanted).
/// </summary>
[Packet(PacketType.ClientGamePkWantedRegister)]
public sealed class PkWantedRegisterHandler(WantedBountyService bounties) : PacketHandler<CLIENT_GAME_PK_WANTED_REGISTER>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_PK_WANTED_REGISTER req)
    {
        var reply = new GAME_CLIENT_PK_WANTED_REGISTER();

        if (ctx.Session.CharacterId is not { } characterId)
        {
            reply.Result = (uint)PacketError.CommonNotExistsCharacter;
        }
        else
        {
            var registration = await bounties.RegisterAsync(
                characterId,
                (long)req.WantedUserUid,
                (int)req.WantedPrizeType,
                (long)req.WantedPrize);

            reply.Result = (uint)registration.Error;
            reply.Nickname = registration.Nickname;
            reply.Newregistered = registration.New ? 1u : 0u;
            reply.ChangeCostList.AddRange(registration.Costs);
        }

        await ctx.SendAsync(PacketType.GameClientPkWantedRegister, reply);
    }
}
