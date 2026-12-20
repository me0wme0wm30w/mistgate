namespace Mistgate.Admin.Components.Pages.WorldEvents;

/// <summary>The "open now" form of a guild war site: registration, or a round with its ready and battle lengths.</summary>
public sealed class WarForceInput
{
    public bool Application { get; set; }

    public int Round { get; set; } = 1;

    public int ReadyMinutes { get; set; } = 1;

    public int BattleMinutes { get; set; } = 30;

    public int ApplicationMinutes { get; set; } = 10;
}
