namespace web.Repositories.Groups.Dtos;

public class GroupDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int MemberCount { get; set; }

    /// <summary>Antal begivenheder, hvor gruppen er valgt som målgruppe.</summary>
    public int EventCount { get; set; }
    public DateTime CreatedAt { get; set; }
}
