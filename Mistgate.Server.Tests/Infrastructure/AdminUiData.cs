using Mistgate.Domain.Accounts;
using Mistgate.Domain.Characters;
using Mistgate.Game.Costs;

namespace Mistgate.Server.Tests.Infrastructure;

/// <summary>Players created directly in an admin test host's database for the panel tests.</summary>
public static class AdminUiData
{
    public static Task<long> CreateCharacterAsync(AdminTestHost host, string name, int level = 30) =>
        host.WithDbAsync(async db =>
        {
            var account = new Account { Login = $"test:{Guid.NewGuid():N}", PlayerKey = Guid.NewGuid().ToString("N") };
            var character = new Character { Account = account, Name = name, ClassId = 1, Level = level };
            character.Currencies.Add(new CharacterCurrency { CostSubType = MoneyId.Copper, Amount = 1234 });

            db.Characters.Add(character);
            await db.SaveChangesAsync();

            return character.Id;
        });
}
