using System.ComponentModel.DataAnnotations;

namespace Mistgate.Admin.Components.Pages.Account;

/// <summary>The password change form.</summary>
public sealed class PasswordInput
{
    [Required(ErrorMessage = "Enter your current password.")]
    public string CurrentPassword { get; set; } = "";

    [Required(ErrorMessage = "Choose a new password.")]
    public string NewPassword { get; set; } = "";

    [Compare(nameof(NewPassword), ErrorMessage = "The two passwords differ.")]
    public string ConfirmPassword { get; set; } = "";
}
