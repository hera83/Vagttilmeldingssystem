using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using web.Data.Models;
using web.ViewModels.Groups;

namespace web.ViewModels.Events;

/// <summary>
/// De fælles felter i formularerne Opret og Ret begivenhed (som <c>ShiftFormViewModel</c>), så
/// <c>_EventAudiencePartial</c> kan bruge <c>asp-for</c> til begge.
/// </summary>
public abstract class EventFormViewModel : IValidatableObject
{
    [Required(ErrorMessage = "Skriv et navn på begivenheden.")]
    [StringLength(200, ErrorMessage = "Navnet må højst være {1} tegn.")]
    [Display(Name = "Navn")]
    public string Name { get; set; } = string.Empty;

    [StringLength(2000, ErrorMessage = "Beskrivelsen må højst være {1} tegn.")]
    [Display(Name = "Beskrivelse")]
    public string? Description { get; set; }

    [Required(ErrorMessage = "Skriv, hvor begivenheden foregår.")]
    [StringLength(200, ErrorMessage = "Stedet må højst være {1} tegn.")]
    [Display(Name = "Sted")]
    public string Location { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vælg en startdato.")]
    [Display(Name = "Startdato")]
    public DateOnly? StartDate { get; set; }

    [Required(ErrorMessage = "Vælg en slutdato.")]
    [Display(Name = "Slutdato")]
    public DateOnly? EndDate { get; set; }

    /// <summary>Hvem begivenheden er til. Standard er alle brugere.</summary>
    [Display(Name = "Hvem er begivenheden til?")]
    public EventAudience Audience { get; set; } = EventAudience.Everyone;

    /// <summary>De valgte grupper (afkrydsningerne <c>GroupIds</c>). Bruges kun ved udvalgte.</summary>
    public List<Guid> GroupIds { get; set; } = [];

    /// <summary>De valgte enkeltbrugere (afkrydsningerne <c>UserIds</c>). Bruges kun ved udvalgte.</summary>
    public List<Guid> UserIds { get; set; } = [];

    /// <summary>Kun til visning: alle grupper. Fyldes i controlleren, også når en POST fejler.</summary>
    [BindNever]
    public List<GroupOptionViewModel> GroupOptions { get; set; } = [];

    /// <summary>Kun til visning: alle aktive brugere. Fyldes i controlleren, også når en POST fejler.</summary>
    [BindNever]
    public List<EventUserOptionViewModel> UserOptions { get; set; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        foreach (var result in EventsViewModelMapper.ValidatePeriod(StartDate, EndDate))
        {
            yield return result;
        }

        // En begivenhed til udvalgte uden nogen valgt kunne ingen se. Det vil admin aldrig.
        if (Audience == EventAudience.Selected && GroupIds.Count == 0 && UserIds.Count == 0)
        {
            yield return new ValidationResult("Vælg mindst én gruppe eller bruger, eller vælg Alle brugere.", [nameof(GroupIds)]);
        }
    }
}
