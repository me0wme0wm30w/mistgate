using Mistgate.Game.Stats;
using Mistgate.Game.World;
using Mistgate.Net.Handling;

namespace Mistgate.Game.Gamemaster;

/// <summary>/hp &lt;hp&gt; [mp]: set your live HP (and MP) (potion / regen tests).</summary>
[GamemasterCommand("hp")]
public sealed class GamemasterHpCommand(VitalsRegenRegistry vitals) : IGamemasterCommand
{
    public async Task<string?> RunAsync(PacketContext ctx, PlayerEntity me, GamemasterArgs args)
    {
        me.SetHp((int)Math.Clamp(args.Long(1, me.MaxHp), 1, Math.Max(1, me.MaxHp)));

        if (args.Long(2, -1) >= 0)
        {
            var currentMana = vitals.Mana(me.CharacterId) ?? 0;
            vitals.AddMana(me.CharacterId, (int)(args.Long(2) - currentMana));
        }

        await vitals.PushAsync(me);

        return $"gm: hp {me.Hp}/{me.MaxHp} mp {vitals.Mana(me.CharacterId)}";
    }
}
