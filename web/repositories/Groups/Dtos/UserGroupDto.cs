namespace web.Repositories.Groups.Dtos;

/// <summary>Én brugers medlemskab af én gruppe (til lister over brugernes grupper).</summary>
public class UserGroupDto
{
    public Guid UserId { get; set; }
    public Guid GroupId { get; set; }
    public string GroupName { get; set; } = string.Empty;

    /// <summary>Navnet på brugerens barn i gruppen, eller tom, hvis det mangler (step 27).</summary>
    public string ChildName { get; set; } = string.Empty;
}
