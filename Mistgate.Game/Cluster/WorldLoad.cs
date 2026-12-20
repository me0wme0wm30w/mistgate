namespace Mistgate.Game.Cluster;

/// <summary>
/// One world's population on one node: players on it, expedition and Domination visitors bound for it.
/// </summary>
public sealed record WorldLoad(int WorldId, int Online, int Expedition, int Conquer);
