using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace web.ViewModels.Mailbox;

/// <summary>
/// Skriv ny mail til en person, en gruppe eller alle brugere (step 30). ToAddress bruges kun ved Person og GroupId kun ved
/// Group: controlleren fjerner valideringen af det felt, der ikke bruges (UnusedFields).
/// </summary>
public class ComposeMailboxViewModel
{
    [EnumDataType(typeof(ComposeRecipientType), ErrorMessage = "Vælg, hvem der skal have mailen.")]
    [Display(Name = "Hvem skal have mailen?")]
    public ComposeRecipientType RecipientType { get; set; } = ComposeRecipientType.Person;

    [Required(ErrorMessage = "Skriv modtagerens e-mail.")]
    [EmailAddress(ErrorMessage = "Skriv en gyldig e-mailadresse.")]
    [StringLength(200, ErrorMessage = "Adressen må højst være {1} tegn.")]
    [Display(Name = "Til")]
    public string ToAddress { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vælg en gruppe.")]
    [Display(Name = "Gruppe")]
    public Guid? GroupId { get; set; }

    [Required(ErrorMessage = "Skriv et emne.")]
    [StringLength(300, ErrorMessage = "Emnet må højst være {1} tegn.")]
    [Display(Name = "Emne")]
    public string Subject { get; set; } = string.Empty;

    [Required(ErrorMessage = "Skriv en besked.")]
    [StringLength(20000, ErrorMessage = "Beskeden må højst være {1} tegn.")]
    [Display(Name = "Besked")]
    public string Body { get; set; } = string.Empty;

    /// <summary>Kun visning: brugere til forslagslisten (datalist). Fyldes igen, når formularen vises igen.</summary>
    [BindNever]
    public List<RecipientOptionViewModel> Recipients { get; set; } = [];

    /// <summary>Kun visning: grupperne med antal aktive medlemmer. Fyldes igen, når formularen vises igen.</summary>
    [BindNever]
    public List<GroupOptionViewModel> GroupOptions { get; set; } = [];

    /// <summary>Kun visning: antal aktive brugere (Alle brugere).</summary>
    [BindNever]
    public int AllCount { get; set; }

    /// <summary>De felter, der ikke bruges ved det valgte RecipientType, og hvis validering derfor ignoreres.</summary>
    public IEnumerable<string> UnusedFields()
    {
        if (RecipientType != ComposeRecipientType.Person)
        {
            yield return nameof(ToAddress);
        }

        if (RecipientType != ComposeRecipientType.Group)
        {
            yield return nameof(GroupId);
        }
    }
}
