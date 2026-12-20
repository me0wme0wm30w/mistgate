using Mistgate.Protocol;

namespace Mistgate.Game.Items;

/// <summary>
/// The packet error a growth action answers when <see cref="ItemOpsService.ChargeAsync"/> refuses to take its price.
/// </summary>
public static class ChargeErrors
{
    public static int ToPacketError(int chargeResult) => chargeResult switch
    {
        ItemOpsService.Ok => 0,
        ItemOpsService.ErrCost => (int)PacketError.ItemSmallCostValue,
        ItemOpsService.ErrMaterial => (int)PacketError.ItemSmallMaterialCount,
        ItemOpsService.ErrLocked => (int)PacketError.ItemLockItem,
        ItemOpsService.ErrNotFound => (int)PacketError.ItemNotExistsMaterialItem,
        _ => (int)PacketError.CommonTryAgainInAFewMinutes,
    };
}
