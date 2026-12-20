using Mistgate.Updater.Installation.Models;

namespace Mistgate.Updater.Installation;

/// <summary>Written before a swap starts and deleted when it completes; still present on boot = the swap was interrupted.</summary>
public sealed record SwapJournal(IReadOnlyList<SwapItem> Items);
