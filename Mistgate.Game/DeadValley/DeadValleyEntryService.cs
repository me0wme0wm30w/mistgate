using Mistgate.Domain.Content;
using Mistgate.Game.Characters;
using Mistgate.Game.Instances;
using Mistgate.Game.World;

namespace Mistgate.Game.DeadValley;

/// <summary>
/// A player arriving in the Dead Valley with a running valley stay joins the battle of its valley zone, and its stay ends
/// with that battle. A battle of its own that is already over is finished first (score, log, rewards, result), so an
/// entrant never goes back into an ended battle. A fighter joining a running battle is shown the icons on its map.
/// </summary>
public sealed class DeadValleyEntryService(
    DeadValleyService valley,
    ContentProgressService progress,
    DeadValleyRulesRegistry rules,
    DeadValleyBattleRegistry battles,
    DeadValleyWaveRegistry waves,
    InstanceRegistry instances)
{
    public async Task OnEnteredAsync(PlayerEntity player, Zone zone)
    {
        if (!rules.IsValley(zone.StageId))
        {
            return;
        }

        var stay = await progress.FindAsync(player.CharacterId, ContentKinds.DungeonStay, DungeonService.DeadValley);
        if (stay is not { Value: not 0 })
        {
            return;
        }

        if (battles.BattleOver(player.CharacterId, UnixTime.Now))
        {
            await valley.FinishBattleAsync(player.CharacterId);
        }

        var endsAt = await battles.JoinAsync(zone, player, (int)stay.Value, stay.Time);
        if (endsAt > 0 && stay.Time > 0 && endsAt != stay.Time)
        {
            stay.Time = endsAt;
            ContentProgressService.Touch(stay);
            await progress.SaveAsync();
            instances.WatchStay(player.CharacterId, DungeonService.DeadValley, endsAt);
        }

        waves.Start();
        await waves.ShowIconsAsync(zone.Uid, player);
    }
}
