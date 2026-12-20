using Mistgate.Game.Buffs;
using Mistgate.Game.World;
using Mistgate.Net.Handling;

namespace Mistgate.Game.Gamemaster;

/// <summary>/buff &lt;buffId&gt; [level] | /buff -&lt;buffId&gt;: attach / remove a BUFF on yourself.</summary>
[GamemasterCommand("buff")]
public sealed class GamemasterBuffCommand(BuffRegistry buffs) : IGamemasterCommand
{
    public async Task<string?> RunAsync(PacketContext ctx, PlayerEntity me, GamemasterArgs args)
    {
        // "-<id>" removes: strip the sign before parsing, or the id reads as a negative number and fails validation.
        var word = args[1];
        var remove = word.StartsWith('-');

        if (!int.TryParse(remove ? word[1..] : word, out var buffId) || buffId <= 0)
        {
            return "gm: usage /buff <buffId> [level] | /buff -<buffId> (remove)";
        }

        var key = BuffRegistry.Player(me.CharacterId);
        if (remove)
        {
            return await buffs.DetachAsync(key, buffId) ? $"gm: buff {buffId} removed" : "gm: not active";
        }

        var level = (int)Math.Max(1, args.Long(2, 1));
        var result = await buffs.AttachAsync(key, buffId, level, roll: false);

        if (result.Buff is not { } buff)
        {
            return $"gm: buff {buffId} not attached ({result.Outcome})";
        }

        var duration = buff.Infinite ? "infinite" : $"{buff.LeftSeconds(DateTime.UtcNow):0.#}s";

        return $"gm: buff {buff.Id} {result.Outcome} lv {buff.Level} x{buff.Stacks} {duration}";
    }
}
