namespace Mistgate.Game.Characters;

/// <summary>A change to one play-data counter: added to its total, or (<see cref="Absolute"/>) a value it reached.</summary>
public readonly record struct PlayDataChange(int PlayDataId, long Amount, bool Absolute);
