using Mistgate.Game.Growth;
using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Masteryslot;

/// <summary>
/// CLIENT_GAME_UPGRADE_MASTERY {slot_number}: one mastery level attempt -> GAME_CLIENT_UPGRADE_MASTERY.
/// </summary>
[Packet(PacketType.ClientGameUpgradeMastery)]
public sealed class UpgradeMasteryHandler(MasteryService mastery, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_UPGRADE_MASTERY>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_UPGRADE_MASTERY req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var slotNumber = (int)req.SlotNumber;
        var changes = new ItemChanges();

        var (result, succeeded) = await mastery.UpgradeAsync(characterId, slotNumber, changes);
        if (result == ItemOpsService.Ok)
        {
            await mastery.SaveAsync();
        }

        var slot = await mastery.SlotAsync(characterId, slotNumber);
        var reply = new GAME_CLIENT_UPGRADE_MASTERY
        {
            Result = (uint)result,
            SlotNumber = req.SlotNumber,
            IsSuccess = succeeded,
            MasteryLevel = (uint)slot.MasteryCount,
            CostInfo = changes.Costs.FirstOrDefault(),
        };
        reply.UpdateItems.AddRange(changes.Stacks);
        await ctx.SendAsync(PacketType.GameClientUpgradeMastery, reply);

        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }
}
