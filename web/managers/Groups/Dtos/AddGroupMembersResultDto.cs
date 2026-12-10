namespace web.Managers.Groups.Dtos;

public class AddGroupMembersResultDto
{
    public bool GroupFound { get; set; }

    /// <summary>Antal brugere, der blev tilføjet. Ukendte, deaktiverede og brugere, der allerede er medlem, tæller ikke med.</summary>
    public int Added { get; set; }
}
