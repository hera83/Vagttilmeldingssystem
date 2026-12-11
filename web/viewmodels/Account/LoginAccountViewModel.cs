using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace web.ViewModels.Account;

public class LoginAccountViewModel
{
    [Required(ErrorMessage = "Skriv din e-mail.")]
    [Display(Name = "E-mail")]
    public string UserName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Skriv din adgangskode.")]
    [DataType(DataType.Password)]
    [Display(Name = "Adgangskode")]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "Husk mig")]
    public bool RememberMe { get; set; }

    public string? ReturnUrl { get; set; }

    /// <summary>Kun til visning: kan forældre selv oprette en bruger (step 25)? Så vises knappen Opret bruger.</summary>
    [BindNever]
    public bool RegistrationOpen { get; set; }

    /// <summary>Kun til visning: brugeren er lige oprettet og kommer fra Opret bruger. Så vises en henvisning til at installere appen.</summary>
    [BindNever]
    public bool JustRegistered { get; set; }

    /// <summary>
    /// Kun til visning: første visning af login-siden (GET). Så sætter pwa.js "Husk mig" til i den installerede app (step 31).
    /// Ikke når siden vises igen efter en fejl, så brugerens eget valg bevares.
    /// </summary>
    [BindNever]
    public bool PreselectRememberMeInApp { get; set; }
}
