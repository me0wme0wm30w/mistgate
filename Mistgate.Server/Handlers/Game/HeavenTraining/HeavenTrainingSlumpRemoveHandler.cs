using Mistgate.Game.Growth;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.HeavenTraining;

/// <summary>
/// CLIENT_GAME_HEAVEN_TRAINING_SLUMP_REMOVE {GroupId} -> clears an expired slump ->
/// GAME_CLIENT_HEAVEN_TRAINING_SLUMP_REMOVE.
/// </summary>
[Packet(PacketType.ClientGameHeavenTrainingSlumpRemove)]
public sealed class HeavenTrainingSlumpRemoveHandler(HeavenTrainingService heaven, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_HEAVEN_TRAINING_SLUMP_REMOVE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_HEAVEN_TRAINING_SLUMP_REMOVE req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var (result, expireTime) = await heaven.RemoveSlumpAsync(characterId, req.GroupId);

        var reply = new GAME_CLIENT_HEAVEN_TRAINING_SLUMP_REMOVE
        {
            Result = result,
            GroupId = req.GroupId,
            ExpireTime = (int)expireTime,
        };
        await ctx.SendAsync(PacketType.GameClientHeavenTrainingSlumpRemove, reply);

        if (ctx.Session.CharacterId is { } currentCharacterId)
        {
            await stats.PushAsync(ctx, currentCharacterId);
        }
    }
}
