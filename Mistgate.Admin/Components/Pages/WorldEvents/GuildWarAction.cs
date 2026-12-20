namespace Mistgate.Admin.Components.Pages.WorldEvents;

/// <summary>Operator actions on a guild war site that need only a confirmation.</summary>
public enum GuildWarAction
{
    /// <summary>End the current phase of an operator run.</summary>
    End,

    /// <summary>Drop the operator run: back to the table schedule.</summary>
    Clear,

    /// <summary>Call the current cycle off.</summary>
    Cancel,
}
