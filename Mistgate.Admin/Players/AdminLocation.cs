namespace Mistgate.Admin.Players;

/// <summary>Where a character is: its stage (STAGE id) and position.</summary>
public sealed record AdminLocation(int StageId, float X, float Y, float Z);
