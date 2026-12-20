namespace Mistgate.Game.Settings;

/// <summary>Cluster message: the operator changed a setting on <see cref="FromNode"/>; the others reload theirs.</summary>
public sealed record GameSettingsChanged(string FromNode, string Key);
