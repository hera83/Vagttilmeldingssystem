namespace web.ViewModels.Groups;

/// <summary>De brugere, der er afkrydset under Tilføj medlemmer.</summary>
public class AddMembersGroupsViewModel
{
    public List<Guid> UserIds { get; set; } = [];

    /// <summary>Søgningen, siden blev vist med, så den bevares efter tilføjelsen.</summary>
    public string? Search { get; set; }
}
