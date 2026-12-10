namespace web.ViewModels.Groups;

public class GroupCandidateRowViewModel
{
    public Guid UserId { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
}
