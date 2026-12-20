using Mistgate.Game.Items;
using Mistgate.Game.Mail;
using Mistgate.Game.World;
using Mistgate.Net.Handling;

namespace Mistgate.Game.Gamemaster;

/// <summary>
/// /mail &lt;itemId&gt; [count] [costSubType amount]: system mail to yourself with attachments (collect it from the
/// mailbox).
/// </summary>
[GamemasterCommand("mail")]
public sealed class GamemasterMailCommand(ItemOpsService itemOps, MailService mail) : IGamemasterCommand
{
    /// <summary>"/mail item count costSubType amount": the cost attachment needs all five words.</summary>
    private const int WordsWithCost = 5;

    public async Task<string?> RunAsync(PacketContext ctx, PlayerEntity me, GamemasterArgs args)
    {
        var itemId = (int)args.Long(1);
        if (itemId > 0 && itemOps.Def(itemId) is null)
        {
            return $"gm: unknown item {itemId}";
        }

        var costs = args.Count >= WordsWithCost ? new[] { ((int)args.Long(3), args.Long(4)) } : [];
        (int, int)[]? items = itemId > 0 ? [(itemId, (int)Math.Max(1, args.Long(2, 1)))] : null;

        var sent = await mail.SendSystemAsync(me.CharacterId, "GM", "gm mail", items, costs);

        return $"gm: mail {sent.Id} sent";
    }
}
