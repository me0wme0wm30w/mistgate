using Mistgate.Domain.Characters;
using Mistgate.Game.World;

namespace Mistgate.Game.Stats;

/// <summary>
/// The live vitals of an online character are newer than its stored ones (those are written every few regeneration
/// ticks): HP on its world entity, mana and dragon rage in <see cref="VitalsRegenRegistry"/>. A warp builds the
/// character's next entity and its warp packets from the record, so it copies the live values onto it first.
/// </summary>
public sealed class LiveVitalsRegistry(WorldService world, VitalsRegenRegistry regen)
{
    /// <summary>Overwrite the record's HP / mana / rage with the live values (not saved); offline characters are left as they are.</summary>
    public void CopyTo(Character character)
    {
        if (world.Find(character.Id) is { } live)
        {
            character.Vitals.Hp = Math.Max(0, live.Hp);
        }

        if (regen.Find(character.Id) is { } entry)
        {
            character.Vitals.Mana = entry.Mana;
            character.Vitals.Rage = entry.Rage;
        }
    }
}
