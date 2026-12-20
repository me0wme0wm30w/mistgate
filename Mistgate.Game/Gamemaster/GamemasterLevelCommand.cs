using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Persistence;

namespace Mistgate.Game.Gamemaster;

/// <summary>/level &lt;n&gt;: set the character level (dungeon entry tests; relog / stats refresh to see it).</summary>
[GamemasterCommand("level")]
public sealed class GamemasterLevelCommand(GameDbContext db) : IGamemasterCommand
{
    public async Task<string?> RunAsync(PacketContext ctx, PlayerEntity me, GamemasterArgs args)
    {
        var character = await db.Characters.FindAsync(me.CharacterId);
        if (character is null || args.Long(1) <= 0)
        {
            return "gm: usage /level <n>";
        }

        character.Level = (int)args.Long(1);
        me.Level = character.Level;

        await db.SaveChangesAsync();

        return $"gm: level {character.Level}";
    }
}
