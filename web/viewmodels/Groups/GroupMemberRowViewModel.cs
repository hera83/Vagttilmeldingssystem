namespace web.ViewModels.Groups;

public class GroupMemberRowViewModel
{
    public Guid UserId { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public bool IsActive { get; set; }

    /// <summary>Navnet på medlemmets barn i gruppen, eller tom, hvis det mangler (step 27).</summary>
    public string ChildName { get; set; } = string.Empty;
}
