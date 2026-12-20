using Mistgate.Game.Matching;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Matching;

/// <summary>
/// CLIENT_WORLD_MATCHING_REQ -> joins (dungeon index != 0) or leaves (0) the dungeon matching queue;
/// WORLD_CLIENT_MATCHING_REQ.
/// </summary>
[Packet(PacketType.ClientWorldMatchingReq)]
public sealed class MatchingReqHandler(MatchingRegistry matching) : PacketHandler<CLIENT_WORLD_MATCHING_REQ>
{
    private const uint ResultOk = 0;
    /// <summary>A session without a character: the game ends for it, as for every request that needs one.</summary>
    private const uint NoCharacter = (uint)PacketError.CommonNotExistsCharacter;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_MATCHING_REQ req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            var failed = new WORLD_CLIENT_MATCHING_REQ { Result = NoCharacter };
            await ctx.SendAsync(PacketType.WorldClientMatchingReq, failed);
            return;
        }

        matching.Enqueue(characterId, req.DungeonIndex);

        var leaving = req.DungeonIndex == 0;
        ctx.Log.LogInformation(
            "matching: {Id} {Action} dungeon {Dungeon} ({Waiting} waiting)",
            characterId,
            leaving ? "left" : "queued for",
            req.DungeonIndex,
            leaving ? 0 : matching.Waiting(req.DungeonIndex).Count);

        await ctx.SendAsync(PacketType.WorldClientMatchingReq, new WORLD_CLIENT_MATCHING_REQ { Result = ResultOk });
    }
}
