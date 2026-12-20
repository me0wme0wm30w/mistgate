using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Mistgate.Game.Characters;
using Mistgate.Net.Handling;

namespace Mistgate.Game.Achievements;

/// <summary>
/// Applies play-data counter changes in a scope of their own, outside the unit of work of the game flow that counted
/// them: a failed count is logged and never reaches that flow. The changed counters are pushed to their player (when
/// online) in one play-data sync per character.
/// </summary>
public sealed class PlayDataRecorderRegistry(
    IServiceScopeFactory scopes,
    PlayDataRegistry registry,
    ILogger<PlayDataRecorderRegistry> log)
{
    public Task RecordAsync(long characterId, IEnumerable<PlayDataEvent> events, long amount = 1)
    {
        return RecordManyAsync(null, [new PlayDataBatch(characterId, registry.Changes(events, amount))]);
    }

    /// <summary>
    /// Every batch in one scope, one character's batches applied together; <paramref name="ctx"/> pushes to its own
    /// player directly.
    /// </summary>
    public async Task RecordManyAsync(PacketContext? ctx, IReadOnlyCollection<PlayDataBatch> batches)
    {
        var counted = batches
            .Where(batch => batch.CharacterId > 0 && batch.Changes.Count > 0)
            .GroupBy(batch => batch.CharacterId)
            .Select(group => new PlayDataBatch(group.Key, group.SelectMany(batch => batch.Changes).ToList()))
            .ToList();
        if (counted.Count == 0)
        {
            return;
        }

        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var progress = scope.ServiceProvider.GetRequiredService<ProgressService>();
            var contexts = scope.ServiceProvider.GetRequiredService<CharacterContextService>();

            foreach (var batch in counted)
            {
                await ApplyAsync(progress, contexts.For(ctx, batch.CharacterId, log), batch);
            }
        }
        catch (Exception exception)
        {
            log.LogWarning(exception, "play data: counting failed");
        }
    }

    private async Task ApplyAsync(ProgressService progress, PacketContext? ctx, PlayDataBatch batch)
    {
        try
        {
            await progress.AddPlayDataAsync(ctx, batch.CharacterId, batch.Changes);
        }
        catch (Exception exception)
        {
            log.LogWarning(exception, "play data: counting for character {CharacterId} failed", batch.CharacterId);
        }
    }
}
