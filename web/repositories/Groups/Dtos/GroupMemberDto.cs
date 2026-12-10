namespace web.Repositories.Groups.Dtos;

/// <summary>En bruger, der er medlem af en gruppe.</summary>
public class GroupMemberDto
{
    public Guid UserId { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public bool IsActive { get; set; }
}
