using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using web.ViewModels.Groups;

namespace web.ViewModels.Users;

public class EditUsersViewModel : IGroupChildrenForm
{
    [Required(ErrorMessage = "Skriv brugerens e-mail.")]
    [EmailAddress(ErrorMessage = "Skriv en gyldig e-mailadresse.")]
    [StringLength(100, ErrorMessage = "E-mailen må højst være {1} tegn.")]
    [Display(Name = "E-mail (brugernavn)")]
    public string UserName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Skriv brugerens navn.")]
    [StringLength(200, ErrorMessage = "Navnet må højst være {1} tegn.")]
    [Display(Name = "Navn")]
    public string DisplayName { get; set; } = string.Empty;

    [Display(Name = "Administrator")]
    public bool IsAdmin { get; set; }

    [Display(Name = "Aktiv (kan logge ind)")]
    public bool IsActive { get; set; }

    /// <summary>Kun til visning: er det den indloggede administrators egen konto?</summary>
    public bool IsCurrentUser { get; set; }

    /// <summary>De grupper, brugeren skal være medlem af (afkrydsningerne <c>GroupIds</c>).</summary>
    public List<Guid> GroupIds { get; set; } = [];

    /// <summary>
    /// Barnets navn ved hver afkrydset gruppe (<c>ChildNames[&lt;gruppe-id&gt;]</c>). Valgfrit for administratoren (step 27);
    /// mangler det, er brugerens profil ikke udfyldt, og brugeren skriver det selv på Min profil.
    /// </summary>
    [GroupChildNames(required: false)]
    [Display(Name = "Barnets navn")]
    public Dictionary<Guid, string?> ChildNames { get; set; } = [];

    /// <summary>Kun til visning: alle grupper. Fyldes i controlleren, også når en POST fejler.</summary>
    [BindNever]
    public List<GroupOptionViewModel> GroupOptions { get; set; } = [];
}
