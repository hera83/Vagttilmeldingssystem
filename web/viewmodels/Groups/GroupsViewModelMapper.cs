using web.Managers.Groups.Dtos;
using web.Repositories.Groups.Dtos;

namespace web.ViewModels.Groups;

public static class GroupsViewModelMapper
{
    public static IndexGroupsViewModel ToIndexGroupsViewModel(this List<GroupDto> groups) => new()
    {
        Groups = groups.Select(x => new GroupListItemViewModel { Id = x.Id, Name = x.Name, MemberCount = x.MemberCount, EventCount = x.EventCount }).ToList()
    };

    public static EditGroupsViewModel ToEditGroupsViewModel(this GroupDto group) => new() { Id = group.Id, Name = group.Name };

    public static MembersGroupsViewModel ToMembersGroupsViewModel(this GroupMembersOverviewDto overview, string? search) => new()
    {
        GroupId = overview.Group.Id,
        GroupName = overview.Group.Name,
        Search = search,
        Members = overview.Members.Select(x => new GroupMemberRowViewModel
        {
            UserId = x.UserId,
            DisplayName = x.DisplayName,
            UserName = x.UserName,
            IsActive = x.IsActive,
            ChildName = x.ChildName
        }).ToList(),
        Candidates = overview.Candidates.Select(x => new GroupCandidateRowViewModel
        {
            UserId = x.Id,
            DisplayName = x.DisplayName,
            UserName = x.UserName
        }).ToList(),
        CandidateTotal = overview.CandidateTotal
    };

    public static List<GroupOptionViewModel> ToGroupOptionViewModels(this List<GroupDto> groups) =>
        groups.Select(x => new GroupOptionViewModel { Id = x.Id, Name = x.Name, MemberCount = x.MemberCount }).ToList();

    public static string MemberCountText(int count) => count == 1 ? "1 medlem" : $"{count} medlemmer";

    /// <summary>De afkrydsede grupper med barnets navn ved hver (trimmet; tomt, hvis det ikke er skrevet). Samme gruppe to gange tæller én gang.</summary>
    public static List<SetUserGroupDto> ToSetUserGroupDtos(this IGroupChildrenForm form) =>
        form.GroupIds.Distinct()
            .Select(id => new SetUserGroupDto { GroupId = id, ChildName = form.ChildNames.GetValueOrDefault(id)?.Trim() ?? string.Empty })
            .ToList();

    /// <summary>Fylder afkrydsningen og børnenes navne ud fra brugerens medlemskaber (formularerne viser dem igen).</summary>
    public static void SetGroups(this IGroupChildrenForm form, IEnumerable<UserGroupDto> memberships)
    {
        form.GroupIds.Clear();
        form.ChildNames.Clear();
        foreach (var membership in memberships)
        {
            form.GroupIds.Add(membership.GroupId);
            form.ChildNames[membership.GroupId] = membership.ChildName;
        }
    }

    /// <summary>"Anna Hansen (6A)", eller "6A (barnets navn mangler)", når forælderen ikke har skrevet det.</summary>
    public static string ToChildText(string childName, string groupName) =>
        string.IsNullOrWhiteSpace(childName) ? $"{groupName} (barnets navn mangler)" : $"{childName} ({groupName})";
}
