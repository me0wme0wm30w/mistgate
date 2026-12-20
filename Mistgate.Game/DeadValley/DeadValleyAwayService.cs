using Mistgate.Game.Characters;
using Mistgate.Game.Instances;
using Mistgate.Game.Warp;
using Mistgate.Game.World;

namespace Mistgate.Game.DeadValley;

/// <summary>
/// Ends the Dead Valley battle of a fighter who was not there when it ran out: the battle is finished (score, log,
/// rewards; the result goes to its live session if it is online) and its valley stay, now over, is ended. A fighter
/// offline with its saved position in the valley is moved to the valley's return point, as when its stay runs out in the
/// valley. A newer valley stay (the character entered again) is left alone.
/// </summary>
public sealed class DeadValleyAwayService(
    DeadValleyService valley,
    DeadValleyRulesRegistry rules,
    DungeonService dungeons,
    CharacterService characters,
    WarpService warps,
    WorldService world,
    InstanceTimerService timers)
{
    public async Task FinishAsync(long characterId)
    {
        var stay = await dungeons.StayAsync(characterId, DungeonService.DeadValley);
        var stayOver = stay is { Value: not 0 } && stay.Time <= UnixTime.Now;

        // still in the valley: its stay's own end finishes the battle and sends it back
        if (stayOver && world.Find(characterId) is { } player && rules.IsValley(player.StageId))
        {
            await timers.ExpireStayAsync(player, DungeonService.DeadValley);
            return;
        }

        await valley.FinishBattleAsync(characterId);
        if (!stayOver)
        {
            return;
        }

        var (_, returnStage) = await dungeons.LeaveAsync(characterId, DungeonService.DeadValley);
        await MoveOutIfOfflineAsync(characterId, returnStage);
    }

    private async Task MoveOutIfOfflineAsync(long characterId, int returnStage)
    {
        var character = await characters.FindAsync(characterId);
        if (world.Find(characterId) is not null || character is null || !rules.IsValley(character.Location.StageId))
        {
            return;
        }

        var target = warps.Return(returnStage > 0 ? returnStage : character.Location.StageId, character.ClassId);
        await characters.SaveLocationAsync(characterId, target.X, target.Y, target.Z, target.StageId);
    }
}
