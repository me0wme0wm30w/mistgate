using Mistgate.Game.Characters;

namespace Mistgate.Game.Achievements;

/// <summary>Play-data counter changes of one character.</summary>
public sealed record PlayDataBatch(long CharacterId, IReadOnlyCollection<PlayDataChange> Changes);
