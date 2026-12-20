using System.ComponentModel.DataAnnotations;

namespace Mistgate.Admin.Components.Pages.Account;

/// <summary>The first-run form: the setup token from the server log and the first owner account.</summary>
public sealed class SetupInput
{
    [Required(ErrorMessage = "Enter the setup token from the server log.")]
    public string Token { get; set; } = "";

    [Required(ErrorMessage = "Choose a username.")]
    public string Username { get; set; } = "";

    [Required(ErrorMessage = "Choose a password.")]
    public string Password { get; set; } = "";

    [Compare(nameof(Password), ErrorMessage = "The two passwords differ.")]
    public string ConfirmPassword { get; set; } = "";
}
