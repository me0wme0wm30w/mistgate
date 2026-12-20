namespace Mistgate.Updater.Installation.Models;

/// <summary>One file or folder of a swap (name relative to the data folder) and whether a live copy existed before it.</summary>
public sealed record SwapItem(string Name, bool HadLive);
