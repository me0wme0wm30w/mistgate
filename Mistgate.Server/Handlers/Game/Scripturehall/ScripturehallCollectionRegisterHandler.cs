using Mistgate.Game.Growth;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Scripturehall;

/// <summary>
/// CLIENT_GAME_SCRIPTUREHALL_COLLECTION_REGISTER {PhaseGroupId, RegisterList} -> consumes matching items into the slots
/// ->
/// GAME_CLIENT_SCRIPTUREHALL_COLLECTION_REGISTER.
/// </summary>
[Packet(PacketType.ClientGameScripturehallCollectionRegister)]
public sealed class ScripturehallCollectionRegisterHandler(ScripturehallService hall, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_SCRIPTUREHALL_COLLECTION_REGISTER>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SCRIPTUREHALL_COLLECTION_REGISTER req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var (result, complete, slots, bag) = await hall.RegisterAsync(characterId, req.PhaseGroupId, req.RegisterList);

        var reply = new GAME_CLIENT_SCRIPTUREHALL_COLLECTION_REGISTER
        {
            Result = result,
            PhaseGroupId = req.PhaseGroupId,
            IsComplete = complete,
        };
        reply.SlotList.AddRange(slots);
        reply.UpdateStackItems.AddRange(bag.StackViews);
        await ctx.SendAsync(PacketType.GameClientScripturehallCollectionRegister, reply);

        if (ctx.Session.CharacterId is { } statsCharacterId)
        {
            await stats.PushAsync(ctx, statsCharacterId);
        }
    }
}
