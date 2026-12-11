using System.ComponentModel.DataAnnotations;
using web.Infrastructure.Authentication;
using web.ViewModels.Profile;

namespace web.ViewModels.Account;

/// <summary>
/// Opret bruger på login-siden (step 25): e-mail og adgangskode plus de samme profilfelter og grupper som Min profil
/// (<see cref="ProfileFormViewModel"/>, views/Shared/_ProfileFieldsPartial.cshtml). Har bevidst intet IsAdmin-felt.
/// </summary>
public class RegisterAccountViewModel : ProfileFormViewModel
{
    [Required(ErrorMessage = "Skriv din e-mail.")]
    [EmailAddress(ErrorMessage = "Skriv en gyldig e-mailadresse.")]
    [StringLength(100, ErrorMessage = "E-mailen må højst være {1} tegn.")]
    [Display(Name = "E-mail")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vælg en adgangskode.")]
    [StringLength(PasswordRules.MaximumLength, MinimumLength = PasswordRules.MinimumLength, ErrorMessage = "Adgangskoden skal være mindst {2} tegn.")]
    [DataType(DataType.Password)]
    [Display(Name = "Adgangskode")]
    public string Password { get; set; } = string.Empty;

    [Compare(nameof(Password), ErrorMessage = "De to adgangskoder er ikke ens.")]
    [DataType(DataType.Password)]
    [Display(Name = "Gentag adgangskode")]
    public string ConfirmPassword { get; set; } = string.Empty;
}
