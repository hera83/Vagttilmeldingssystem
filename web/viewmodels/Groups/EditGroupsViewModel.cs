using System.ComponentModel.DataAnnotations;

namespace web.ViewModels.Groups;

public class EditGroupsViewModel
{
    /// <summary>Kun til visning (links). Id'et kommer fra routen.</summary>
    public Guid Id { get; set; }

    [Required(ErrorMessage = "Skriv et navn på gruppen.")]
    [StringLength(50, ErrorMessage = "Navnet må højst være {1} tegn.")]
    [Display(Name = "Navn")]
    public string Name { get; set; } = string.Empty;
}
