using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Characters;
using Mistgate.Domain.Growth;
using Mistgate.Domain.Items;
using Mistgate.Domain.Progress;
using Mistgate.Game.Rolls;
using Mistgate.Game.Stats;
using Mistgate.Server.Tests.Infrastructure;

namespace Mistgate.Server.Tests.Items;

/// <summary>
/// One server and one logged-in character for the item growth tests: items, currencies and spirit set-ups seeded
/// straight into the database, the growth rolls scripted, and the saved state read back.
/// </summary>
public sealed class GrowthTestBed : IAsyncDisposable
{
    private GrowthTestBed(TestServer server, TestClient client)
    {
        Server = server;
        Client = client;
    }

    public TestServer Server { get; }

    public TestClient Client { get; }

    public long CharacterId => Client.CharacterId;

    public static async Task<GrowthTestBed> StartAsync()
    {
        var server = await TestServer.StartAsync();
        var client = server.Connect(await server.CreateCharacterAsync(level: 60));

        return new GrowthTestBed(server, client);
    }

    /// <summary>The growth rolls land on these fractions of their ranges, in order.</summary>
    public ScriptedRandom Script(params double[] fractions)
    {
        var random = new ScriptedRandom(fractions);
        Server.Get<GrowthRollRegistry>().Random = random;

        return random;
    }

    public Task<long> SeedItemAsync(int itemIndex, int count = 1, int tranceStep = 0, bool locked = false)
    {
        return Server.WithDbAsync(async db =>
        {
            var item = new InventoryItem
            {
                CharacterId = CharacterId,
                ItemIndex = itemIndex,
                StackCount = count,
                TranceStep = tranceStep,
                IsLocked = locked,
            };

            db.Items.Add(item);
            await db.SaveChangesAsync();

            return item.Id;
        });
    }

    public Task SeedCurrencyAsync(int moneyId, long amount)
    {
        return Server.WithDbAsync(db =>
        {
            db.Currencies.Add(new CharacterCurrency { CharacterId = CharacterId, CostSubType = moneyId, Amount = amount });

            return db.SaveChangesAsync();
        });
    }

    /// <summary>An owned spirit in the active spirit deck, wearing <paramref name="itemUid"/> in slot 1.</summary>
    public Task SeedDeckSpiritWearingAsync(int petTid, long itemUid)
    {
        const int deck = 1;
        const int slot = 1;

        return Server.WithDbAsync(db =>
        {
            db.Set<CharacterGrowth>().AddRange(
                new CharacterGrowth { CharacterId = CharacterId, Kind = GrowthKind.Pet, Key = petTid, Grade = 1 },
                new CharacterGrowth
                {
                    CharacterId = CharacterId,
                    Kind = GrowthKind.ActiveDeck,
                    Key = (int)BindingKind.PetDeck,
                    Level = deck,
                });
            db.Set<CharacterSlotBinding>().AddRange(
                Binding(BindingKind.PetDeck, deck, slot, petTid),
                Binding(BindingKind.PetEquip, petTid, slot, itemUid));

            return db.SaveChangesAsync();
        });
    }

    /// <summary>A slot binding, and (deck kinds) that deck made the active one.</summary>
    public Task SeedSlotAsync(BindingKind kind, long owner, int slot, long value, bool activeDeck = false)
    {
        return Server.WithDbAsync(db =>
        {
            db.Set<CharacterSlotBinding>().Add(Binding(kind, owner, slot, value));

            if (activeDeck)
            {
                db.Set<CharacterGrowth>().Add(new CharacterGrowth
                {
                    CharacterId = CharacterId,
                    Kind = GrowthKind.ActiveDeck,
                    Key = (int)kind,
                    Level = (int)owner,
                });
            }

            return db.SaveChangesAsync();
        });
    }

    public Task SetTranceStepAsync(long itemUid, int step)
    {
        return Server.WithDbAsync(async db =>
        {
            var item = await db.Items.FindAsync(itemUid);
            item!.TranceStep = step;
            await db.SaveChangesAsync();
        });
    }

    /// <summary>A status of the character's computed stats.</summary>
    public async Task<long> StatusAsync(int statusId)
    {
        long value = 0;

        await Client.RunAsync<CharacterStatsService>(async (stats, _) =>
        {
            value = (await stats.ComputeAsync(CharacterId))!.Get(statusId);
        });

        return value;
    }

    public Task<InventoryItem?> ItemAsync(long itemUid)
    {
        return Server.WithDbAsync(db => db.Items.AsNoTracking().SingleOrDefaultAsync(item => item.Id == itemUid));
    }

    /// <summary>Units of an item (any stack) the character holds.</summary>
    public Task<int> CountItemAsync(int itemIndex)
    {
        return Server.WithDbAsync(db => db.Items
            .Where(item => item.CharacterId == CharacterId && item.ItemIndex == itemIndex)
            .SumAsync(item => item.StackCount));
    }

    public Task<List<InventoryItem>> ItemsAsync()
    {
        return Server.WithDbAsync(db => db.Items.AsNoTracking().Where(item => item.CharacterId == CharacterId).ToListAsync());
    }

    public Task<long> CurrencyAsync(int moneyId)
    {
        return Server.WithDbAsync(db => db.Currencies
            .Where(currency => currency.CharacterId == CharacterId && currency.CostSubType == moneyId)
            .Select(currency => currency.Amount)
            .SingleOrDefaultAsync());
    }

    public Task<long> PlayDataAsync(int playDataId)
    {
        return Server.WithDbAsync(db => db.Set<CharacterPlayData>()
            .Where(playData => playData.CharacterId == CharacterId && playData.PlayDataId == playDataId)
            .Select(playData => playData.Count)
            .SingleOrDefaultAsync());
    }

    public Task<List<CharacterSlotBinding>> BindingsAsync(BindingKind kind)
    {
        return Server.WithDbAsync(db => db.Set<CharacterSlotBinding>()
            .AsNoTracking()
            .Where(binding => binding.CharacterId == CharacterId && binding.Kind == kind)
            .ToListAsync());
    }

    public ValueTask DisposeAsync() => Server.DisposeAsync();

    private CharacterSlotBinding Binding(BindingKind kind, long owner, int slot, long value)
    {
        return new CharacterSlotBinding { CharacterId = CharacterId, Kind = kind, Owner = owner, Slot = slot, Value = value };
    }
}
