using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using web.Repositories.Profiles.Dtos;
using web.ViewModels.Groups;

namespace web.ViewModels.Profile;

/// <summary>
/// Fælles felter og validering for Min profil og (step 25) Opret bruger på login-siden
/// (views/Shared/_ProfileFieldsPartial.cshtml). Grupperne erstatter klassen (step 24): mindst én skal vælges, og barnets
/// navn skrives ved hver gruppe (step 27).
/// </summary>
public abstract class ProfileFormViewModel : IValidatableObject, IGroupChildrenForm
{
    [Required(ErrorMessage = "Skriv dit fulde navn.")]
    [StringLength(200, ErrorMessage = "Navnet må højst være {1} tegn.")]
    [Display(Name = "Fulde navn")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Skriv din adresse.")]
    [StringLength(300, ErrorMessage = "Adressen må højst være {1} tegn.")]
    [Display(Name = "Adresse")]
    public string Address { get; set; } = string.Empty;

    [Required(ErrorMessage = "Skriv dit telefonnummer.")]
    [StringLength(30, ErrorMessage = "Telefonnummeret må højst være {1} tegn.")]
    [RegularExpression(@"^\+?[0-9][0-9 ]{6,18}[0-9]$", ErrorMessage = "Skriv et gyldigt telefonnummer, fx 12 34 56 78 eller +45 12345678.")]
    [Display(Name = "Telefonnummer")]
    public string Phone { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vælg en trøjestørrelse.")]
    [Display(Name = "Trøjestørrelse")]
    public string ShirtSize { get; set; } = string.Empty;

    [Required(ErrorMessage = "Skriv antal væskebilletter (0, hvis du ikke ønsker nogen).")]
    [Range(0, 50, ErrorMessage = "Væskebilletter skal være mellem {1} og {2}.")]
    [Display(Name = "Væskebilletter")]
    public int? DrinkTickets { get; set; }

    [Required(ErrorMessage = "Vælg antal ark tivolibilletter (0, hvis du ikke ønsker nogen).")]
    [Range(0, 2, ErrorMessage = "Du kan højst få 2 ark tivolibilletter.")]
    [Display(Name = "Tivolibilletter (ark)")]
    public int? TivoliSheets { get; set; }

    /// <summary>De grupper, brugeren er medlem af (afkrydsningerne <c>GroupIds</c>). Mindst én, flere er tilladt.</summary>
    [MinLength(1, ErrorMessage = "Vælg mindst én gruppe.")]
    [Display(Name = "Grupper")]
    public List<Guid> GroupIds { get; set; } = [];

    /// <summary>Barnets navn ved hver afkrydset gruppe (felterne <c>ChildNames[&lt;gruppe-id&gt;]</c>). Påkrævet (step 27).</summary>
    [GroupChildNames(required: true)]
    [Display(Name = "Barnets navn")]
    public Dictionary<Guid, string?> ChildNames { get; set; } = [];

    /// <summary>Kun til visning: alle grupper. Fyldes i controlleren, også når en POST fejler.</summary>
    [BindNever]
    public List<GroupOptionViewModel> GroupOptions { get; set; } = [];

    /// <summary>Kun til visning: valgmulighederne for trøjestørrelse.</summary>
    [BindNever]
    public IReadOnlyList<string> ShirtSizeOptions { get; set; } = ShirtSizes.All;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrEmpty(ShirtSize) && !ShirtSizes.IsValid(ShirtSize))
        {
            yield return new ValidationResult("Vælg en trøjestørrelse fra listen.", [nameof(ShirtSize)]);
        }
    }
}
