using web.Repositories.Groups.Dtos;
using web.Repositories.Users.Dtos;

namespace web.Managers.Groups.Dtos;

/// <summary>En gruppe med medlemmerne og de brugere, der kan tilføjes (aktive, ikke allerede medlem, matcher søgningen).</summary>
public class GroupMembersOverviewDto
{
    public GroupDto Group { get; set; } = new();
    public List<GroupMemberDto> Members { get; set; } = [];
    public List<UserDto> Candidates { get; set; } = [];

    /// <summary>Antal kandidater, der matcher søgningen (Candidates er begrænset).</summary>
    public int CandidateTotal { get; set; }
}
