using Mistgate.Game.Items;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.GameData;

/// <summary>
/// The error table's classes (docs/result-codes.md): the low codes and the generic COMMON_* failures are critical (the
/// player's game ends), so refusals use notice codes instead. Every code the item-growth services refuse with, and
/// every code chosen for the refusals that used to send a critical one, is a notice.
/// </summary>
public sealed class ErrorTableTests
{
    public static TheoryData<int> ItemOpsRefusals => new()
    {
        ItemOpsService.ErrFailed,
        ItemOpsService.ErrNotFound,
        ItemOpsService.ErrMaterial,
        ItemOpsService.ErrCost,
        ItemOpsService.ErrLocked,
        ItemOpsService.ErrMax,
        ItemOpsService.ErrState,
    };

    public static TheoryData<PacketError> ReplyRefusals => new()
    {
        PacketError.WarpNotDoingQuest,
        PacketError.QuestdailyNotClear,
        PacketError.QuestdailyNotPlusReward,
        PacketError.EventPassAlreadyReward,
        PacketError.NotMatchGuildCoopMissionId,
        PacketError.ItemNotEnoughCount,
        PacketError.ItemNotExistItem,
        PacketError.CollectionNotResisterSlot,
        PacketError.CollectionNotResisterItem,
        PacketError.BattlePasspRemiumErrorInvalidBuffId,
        PacketError.DeathPenaltyNotExistData,
        PacketError.CharacterCustomTitleChangeTooLongString,
        PacketError.LoginExitsNick,
        PacketError.UserWrongQuickSlotIndex,
        PacketError.UserCustomizeElementVlaue,
        PacketError.LoginCustomizeElementVlaue,
        PacketError.AuthUnauthorized,
        PacketError.AuthErrorCustomToken,
        PacketError.AuthErrorNotExistSelectWorld,
        PacketError.AuthErrorServerChecking,
    };

    [GameDataTheory]
    [InlineData(PacketError.DbNotData)]
    [InlineData(PacketError.DbDuplicateData)]
    [InlineData(PacketError.DbDeadlock)]
    [InlineData(PacketError.DbCaughtShortItemStackCount)]
    [InlineData(PacketError.DbNotExistsQuest)]
    [InlineData(PacketError.CommonWrongInputData)]
    [InlineData(PacketError.CommonNotExistsCharacter)]
    [InlineData(PacketError.CommonNotTable)]
    [InlineData(PacketError.CommonKickUser)]
    public void Low_and_generic_failure_codes_are_critical(PacketError code)
    {
        Assert.True(ErrorClasses.IsCritical((int)code));
    }

    [GameDataTheory]
    [MemberData(nameof(ItemOpsRefusals))]
    public void Item_growth_refusals_are_notices(int code)
    {
        ErrorClasses.AssertNotice(code);
    }

    [Fact]
    public void Item_growth_refusals_are_distinct()
    {
        int[] codes = [.. ItemOpsRefusals.Cast<object[]>().Select(row => (int)row[0])];

        Assert.Equal(codes.Length, codes.Distinct().Count());
    }

    [GameDataTheory]
    [MemberData(nameof(ReplyRefusals))]
    public void Reply_refusals_are_notices(PacketError code)
    {
        ErrorClasses.AssertNotice((int)code);
    }
}
