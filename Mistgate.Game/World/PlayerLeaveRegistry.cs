using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Mistgate.Game.Achievements;
using Mistgate.Game.Buffs;
using Mistgate.Game.Cluster;
using Mistgate.Game.Combat;
using Mistgate.Game.Duel;
using Mistgate.Game.Stats;

namespace Mistgate.Game.World;

/// <summary>
/// What a player leaving its zone saves and ends: its presence is withdrawn, its duel is lost, its vitals and buffs are
/// saved, its time in the zone counts as time played (play-data, in seconds) and the time it left the world is stamped
/// (shown to others as its last logout once it is offline). Leaving for another zone keeps the player's vitals tracked
/// (regeneration goes on in the new zone); leaving the game stops it and forgets the last stage entered (the next entry
/// counts again) and its combat state (open cast, cooldowns). Each step failing alone is only logged.
/// </summary>
public sealed class PlayerLeaveRegistry(IServiceProvider services, ILogger<PlayerLeaveRegistry> log)
{
    public async Task SaveAsync(PlayerEntity player, bool zoneChange)
    {
        await StepAsync(player, "ending its duel", () => Get<DuelWatchRegistry>().OnPlayerLeftAsync(player));
        await StepAsync(player, "withdrawing presence", () => Get<PresenceDirectoryRegistry>().WithdrawAsync(player));
        await StepAsync(
            player,
            "saving vitals",
            () => Get<VitalsRegenRegistry>().PersistOneAsync(player, stopTracking: !zoneChange));
        await StepAsync(player, "saving buffs", () => Get<BuffRegistry>().OnPlayerLeftAsync(player));
        await StepAsync(player, "counting time played", () => CountTimePlayedAsync(player));

        if (!zoneChange)
        {
            Get<PlayDataStageRegistry>().Leave(player.CharacterId);
            Get<CombatStateRegistry>().EndCast(player.CharacterId);
        }

        await StepAsync(player, "stamping the logout time", () => LogoutStamp.SaveAsync(services, player.CharacterId));
    }

    private Task CountTimePlayedAsync(PlayerEntity player)
    {
        var seconds = (long)(DateTime.UtcNow - player.EnteredAt).TotalSeconds;

        return Get<PlayDataRecorderRegistry>().RecordAsync(player.CharacterId, PlayDataEvents.TimePlayed(), seconds);
    }

    private T Get<T>() where T : notnull => services.GetRequiredService<T>();

    private async Task StepAsync(PlayerEntity player, string step, Func<Task> work)
    {
        try
        {
            await work();
        }
        catch (Exception exception)
        {
            log.LogWarning(exception, "world: {Step} of {Name} failed", step, player.Name);
        }
    }
}
