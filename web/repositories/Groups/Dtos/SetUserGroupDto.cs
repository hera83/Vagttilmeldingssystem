namespace web.Repositories.Groups.Dtos;

/// <summary>En gruppe, brugeren skal være medlem af, og navnet på brugerens barn i gruppen (tomt, hvis det ikke kendes).</summary>
public class SetUserGroupDto
{
    public Guid GroupId { get; set; }
    public string ChildName { get; set; } = string.Empty;
}
