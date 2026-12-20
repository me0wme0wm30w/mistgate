using Mistgate.Game.Items;
using Mistgate.Game.World;
using Mistgate.Net.Handling;

namespace Mistgate.Game.Gamemaster;

/// <summary>/money &lt;costSubType&gt; &lt;amount&gt;: give currency (pushes the cost info).</summary>
[GamemasterCommand("money")]
public sealed class GamemasterMoneyCommand(ItemOpsService itemOps) : IGamemasterCommand
{
    public async Task<string?> RunAsync(PacketContext ctx, PlayerEntity me, GamemasterArgs args)
    {
        var changes = new ItemChanges();

        await itemOps.GiveCostAsync(me.CharacterId, (int)args.Long(1), args.Long(2), changes);
        await itemOps.SaveAsync();
        await ItemOpsService.PushAsync(ctx, changes);

        return changes.Costs.Count > 0
            ? $"gm: money {args.Long(1)} = {changes.Costs[0].CurrentValue}"
            : "gm: usage /money <costSubType> <amount>";
    }
}
