namespace web.Data.Models;

/// <summary>En brugers medlemskab af en gruppe. En bruger kan være medlem af flere grupper.</summary>
public class GroupMember : EntityBase
{
    public Guid GroupId { get; set; }
    public Guid UserId { get; set; }
}
