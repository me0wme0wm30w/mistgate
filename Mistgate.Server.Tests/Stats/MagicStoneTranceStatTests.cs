using Mistgate.Domain.Growth;
using Mistgate.Game.Stats;
using Mistgate.Server.Tests.Infrastructure;
using Mistgate.Server.Tests.Items;
using Xunit;

namespace Mistgate.Server.Tests.Stats;

/// <summary>
/// A slotted magic stone's trance step adds its ITEM_MAGICSTONE_TRANCE value: magic stone 801200004 (ITEM_TYPE 8
/// "Jewel", grade 4, tier 1, status 1 = 1250) at step 1 adds 60 to status 1.
/// </summary>
public sealed class MagicStoneTranceStatTests : IAsyncLifetime
{
    private const int MagicStone = 801200004;
    private const int Status = 1;
    private const int StepOneValue = 60;

    private GrowthTestBed _bed = null!;

    public async Task InitializeAsync()
    {
        _bed = await GrowthTestBed.StartAsync();
    }

    public async Task DisposeAsync() => await _bed.DisposeAsync();

    private async Task<long> StatusAsync()
    {
        long value = 0;

        await _bed.Client.RunAsync<CharacterStatsService>(async (stats, _) =>
        {
            value = (await stats.ComputeAsync(_bed.CharacterId))!.Get(Status);
        });

        return value;
    }

    private Task SlotAsync(long itemUid)
    {
        return _bed.Server.WithDbAsync(db =>
        {
            db.Set<CharacterSlotBinding>().Add(new CharacterSlotBinding
            {
                CharacterId = _bed.CharacterId,
                Kind = BindingKind.MagicStone,
                Slot = 1,
                Value = itemUid,
            });

            return db.SaveChangesAsync();
        });
    }

    [GameDataFact]
    public async Task A_trance_step_of_a_slotted_magic_stone_adds_its_trance_value()
    {
        var plain = await _bed.SeedItemAsync(MagicStone);
        await SlotAsync(plain);
        var withoutTrance = await StatusAsync();

        await _bed.Server.WithDbAsync(async db =>
        {
            var item = await db.Items.FindAsync(plain);
            item!.TranceStep = 1;
            await db.SaveChangesAsync();
        });

        Assert.Equal(withoutTrance + StepOneValue, await StatusAsync());
    }
}
