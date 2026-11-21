using System.ComponentModel.DataAnnotations;
using web.Infrastructure.Authentication;

namespace web.ViewModels.Account;

public class ChangePasswordAccountViewModel
{
    [Required(ErrorMessage = "Skriv din nuværende adgangskode.")]
    [DataType(DataType.Password)]
    [Display(Name = "Nuværende adgangskode")]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Skriv en ny adgangskode.")]
    [StringLength(PasswordRules.MaximumLength, MinimumLength = PasswordRules.MinimumLength, ErrorMessage = "Adgangskoden skal være mindst {2} tegn.")]
    [DataType(DataType.Password)]
    [Display(Name = "Ny adgangskode")]
    public string NewPassword { get; set; } = string.Empty;

    [Compare(nameof(NewPassword), ErrorMessage = "De to adgangskoder er ikke ens.")]
    [DataType(DataType.Password)]
    [Display(Name = "Gentag ny adgangskode")]
    public string ConfirmPassword { get; set; } = string.Empty;
}
