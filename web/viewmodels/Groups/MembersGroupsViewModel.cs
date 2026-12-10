namespace web.ViewModels.Groups;

/// <summary>Administratorens side til en gruppes medlemmer.</summary>
public class MembersGroupsViewModel
{
    public Guid GroupId { get; set; }
    public string GroupName { get; set; } = string.Empty;
    public string? Search { get; set; }
    public List<GroupMemberRowViewModel> Members { get; set; } = [];
    public List<GroupCandidateRowViewModel> Candidates { get; set; } = [];
    public int CandidateTotal { get; set; }
}
