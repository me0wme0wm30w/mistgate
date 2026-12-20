namespace Mistgate.Admin.Components.Pages.Admins;

/// <summary>Changes to an admin account that need a confirmation.</summary>
public enum AdminChange
{
    /// <summary>Disable an enabled account / enable a disabled one.</summary>
    ToggleDisabled,

    Delete,
}
