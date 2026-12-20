namespace Mistgate.Game.Casting;

/// <summary>A running cast of one character.</summary>
public sealed record CastingState(long Token, int Type, ulong Target, uint SubType, bool Auto, DateTime EndsAt);
