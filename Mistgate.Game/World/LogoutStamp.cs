using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Mistgate.Persistence;

namespace Mistgate.Game.World;

/// <summary>Records when a character left the world (Character.LastLogoutAt).</summary>
public static class LogoutStamp
{
    public static async Task SaveAsync(IServiceProvider services, long characterId)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<GameDbContext>();
        var now = DateTime.UtcNow;

        await db.Characters
            .Where(character => character.Id == characterId)
            .ExecuteUpdateAsync(set => set.SetProperty(character => character.LastLogoutAt, now));
    }
}
