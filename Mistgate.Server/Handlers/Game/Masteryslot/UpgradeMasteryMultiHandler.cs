using Mistgate.Game.Growth;
using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Masteryslot;

/// <summary>
/// CLIENT_GAME_UPGRADE_MASTERY_MULTI {slot_number, request_mastery_level}: level repeatedly until the requested level
/// or out of materials -> GAME_CLIENT_UPGRADE_MASTERY_MULTI.
/// </summary>
[Packet(PacketType.ClientGameUpgradeMasteryMulti)]
public sealed class UpgradeMasteryMultiHandler(MasteryService mastery, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_UPGRADE_MASTERY_MULTI>
{
    public const int MaxAttempts = 500;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_UPGRADE_MASTERY_MULTI req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        int slotNumber = (int)req.SlotNumber;
        var changes = new ItemChanges();
        var slot = await mastery.SlotAsync(characterId, slotNumber);

        int result = ItemOpsService.ErrFailed;
        for (int attempt = 0; attempt < MaxAttempts && slot.MasteryCount < req.RequestMasteryLevel; attempt++)
        {
            var (attemptResult, _) = await mastery.UpgradeAsync(characterId, slotNumber, changes);
            if (attemptResult != ItemOpsService.Ok)
            {
                // Report the failure only when no earlier attempt succeeded.
                if (result != ItemOpsService.Ok)
                {
                    result = attemptResult;
                }

                break;
            }

            result = ItemOpsService.Ok;
        }

        if (result == ItemOpsService.Ok)
        {
            await mastery.SaveAsync();
        }

        var reply = new GAME_CLIENT_UPGRADE_MASTERY_MULTI
        {
            Result = (uint)result,
            SlotNumber = req.SlotNumber,
            MasteryLevel = (uint)slot.MasteryCount,
        };
        reply.CostInfo.AddRange(changes.Costs);
        reply.UpdateItems.AddRange(changes.Stacks);
        await ctx.SendAsync(PacketType.GameClientUpgradeMasteryMulti, reply);

        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }
}
