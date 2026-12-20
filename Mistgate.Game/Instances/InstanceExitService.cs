using Microsoft.Extensions.Logging;
using Mistgate.Domain.Characters;
using Mistgate.Game.Characters;
using Mistgate.Game.Warp;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Game.Instances;

/// <summary>
/// Leaving instance dungeons: on request (CLIENT_GAME_INSTANCE_ZONE_OUT, forced warp), when the exit countdown after a clear
/// runs out, when the time limit is over (everyone goes back), and on a (re)login inside an instance stage whose instance is
/// gone. The way out is the escape position saved when the field was left, else STAGE.ReturnWarpLocation.
/// Logs under the InstanceService category.
/// </summary>
public sealed class InstanceExitService(
    InstanceRegistry instances,
    InstanceDefRegistry defs,
    WarpService warps,
    CharacterService characters,
    CharacterContextService contexts,
    ILogger<InstanceExitService> log)
{
    /// <summary>
    /// Before WARP_START of a (re)login: a character saved inside an instance stage whose instance is gone goes back to its
    /// escape position (or the stage's return point) instead of an empty copy of the dungeon.
    /// </summary>
    public async Task ResolveLoginAsync(Character character)
    {
        var stage = character.Location.StageId;
        if (!defs.IsInstanceStage(stage) || instances.Of(character.Id)?.StageId == stage)
        {
            return;
        }

        var escape = await warps.EscapePositionAsync(character.Id);
        var destination = escape is not null && !defs.IsInstanceStage(escape.StageId)
            ? escape
            : warps.Return(stage, character.ClassId);

        if (defs.IsInstanceStage(destination.StageId))
        {
            destination = warps.Escape(stage, character.ClassId);
        }

        await characters.SaveLocationAsync(
            character.Id,
            destination.X,
            destination.Y,
            destination.Z,
            destination.StageId);

        log.LogInformation(
            "instance: {Name} logged in to stage {Stage} without a live instance -> stage {To}",
            character.Name,
            stage,
            destination.StageId);
    }

    /// <summary>The time limit ran out before the clear: everyone is sent back.</summary>
    public async Task FailAsync(InstanceZone instance)
    {
        lock (instance.Sync)
        {
            if (instance.Cleared || instance.Failed)
            {
                return;
            }

            instance.Failed = true;
            instance.ExitAt = UnixTime.Now;
        }

        log.LogInformation("instance {Uid}: dungeon {Dungeon} time over", instance.Uid, instance.Def.DungeonId);

        await ExitAllAsync(instance);
    }

    /// <summary>Send everyone inside back out (exit countdown over / failure).</summary>
    public async Task ExitAllAsync(InstanceZone instance)
    {
        foreach (var player in instance.Zone.Players.Values.ToList())
        {
            if (contexts.For(null, player.CharacterId, log) is { } context)
            {
                await LeaveAsync(context);
            }
        }
    }

    /// <summary>
    /// Leave the current instance (CLIENT_GAME_INSTANCE_ZONE_OUT, party leave, exit timer): back to the escape position
    /// saved when the field was left (WarpService.Return prefers it), else STAGE.ReturnWarpLocation / revival spot.
    /// Returns 0 or a PacketError.
    /// </summary>
    public async Task<int> LeaveAsync(PacketContext ctx)
    {
        if (ctx.Session.CharacterId is not { } characterId || await characters.FindAsync(characterId) is not { } character)
        {
            return (int)PacketError.CommonNotExistsCharacter;
        }

        var instance = instances.Of(characterId);
        instances.Release(characterId);

        var stage = instance?.StageId ?? character.Location.StageId;
        var result = await warps.WarpAsync(ctx, warps.Return(stage, character.ClassId));

        log.LogInformation("instance {Uid}: {Name} left -> {Result}", instance?.Uid ?? 0, character.Name, result);

        return result;
    }
}
