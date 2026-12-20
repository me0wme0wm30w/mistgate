using System.Text.Json;
using Microsoft.Extensions.Logging;
using Mistgate.Updater.Infrastructure.Files;
using Mistgate.Updater.Infrastructure.Json;
using Mistgate.Updater.Installation.Models;

namespace Mistgate.Updater.Installation;

/// <summary>
/// Moves a staged set (tables, navmesh, update-state.json) into place with renames, keeping the replaced items in .update/previous.
/// A journal written first makes an interrupted swap recoverable: on the next boot the previous set is put back, so the server
/// always loads one complete set, old or new, never a mix.
/// </summary>
public sealed class InstallationSwapper(InstallationLayout layout, ILogger<InstallationSwapper> log)
{
    /// <summary>Swaps the staged items with the given names (relative to the data folder) into place.</summary>
    public void Swap(IReadOnlyList<string> names)
    {
        DeleteEntry(layout.Previous);
        Directory.CreateDirectory(layout.Previous);

        var items = names.Select(name => new SwapItem(name, Exists(layout.Live(name)))).ToList();
        var journal = new SwapJournal(items);
        AtomicFile.WriteAllText(layout.Journal, JsonSerializer.Serialize(journal, UpdaterJson.Indented.SwapJournal));

        try
        {
            foreach (var item in items)
            {
                if (item.HadLive)
                {
                    Move(layout.Live(item.Name), layout.Replaced(item.Name));
                }

                Move(layout.Staged(item.Name), layout.Live(item.Name));
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            log.LogError("updater: swap failed ({Error}); restoring the previous set", e.Message);
            RollBack(journal);
            throw;
        }

        File.Delete(layout.Journal);
        log.LogInformation("updater: installed {Items}; the replaced set is in {Previous}", string.Join(", ", names), layout.Previous);
    }

    /// <summary>Completes the rollback of a swap a crash interrupted. True when there was one.</summary>
    public bool RecoverInterrupted()
    {
        if (!File.Exists(layout.Journal))
        {
            return false;
        }

        var journal = JsonSerializer.Deserialize(File.ReadAllText(layout.Journal), UpdaterJson.Default.SwapJournal)
            ?? new SwapJournal([]);

        log.LogWarning("updater: the last swap was interrupted; restoring the previous set");
        RollBack(journal);

        return true;
    }

    /// <summary>
    /// Per item: a replaced copy in previous/ goes back in place; an item that did not exist before is removed; an item never moved
    /// is left alone. Then the journal is deleted.
    /// </summary>
    private void RollBack(SwapJournal journal)
    {
        foreach (var item in journal.Items)
        {
            var live = layout.Live(item.Name);
            var replaced = layout.Replaced(item.Name);

            if (Exists(replaced))
            {
                DeleteEntry(live);
                Move(replaced, live);
            }
            else if (!item.HadLive)
            {
                DeleteEntry(live);
            }
        }

        File.Delete(layout.Journal);
    }

    private static bool Exists(string path) => File.Exists(path) || Directory.Exists(path);

    private static void Move(string from, string to)
    {
        if (Directory.Exists(from))
        {
            Directory.Move(from, to);
        }
        else
        {
            File.Move(from, to);
        }
    }

    private static void DeleteEntry(string path)
    {
        if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive: true);
        }
        else if (File.Exists(path))
        {
            File.Delete(path);
        }
    }
}
