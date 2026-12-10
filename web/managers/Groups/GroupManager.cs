using web.Managers.Groups.Dtos;
using web.Managers.Groups.Interfaces;
using web.Repositories.Groups.Interfaces;
using web.Repositories.Users.Interfaces;

namespace web.Managers.Groups;

public class GroupManager(IGroupRepository groupRepository, IUserRepository userRepository) : IGroupManager
{
    public const int MaxCandidates = 100;

    public async Task<GroupMembersOverviewDto?> GetMembersOverviewAsync(Guid groupId, string? search, CancellationToken cancellationToken = default)
    {
        var group = await groupRepository.GetByIdAsync(groupId, cancellationToken);
        if (group is null)
        {
            return null;
        }

        var members = await groupRepository.GetMembersAsync(groupId, cancellationToken);
        var memberIds = members.Select(x => x.UserId).ToHashSet();
        var text = search?.Trim();

        // Få brugere (én skole), så filtreringen sker i hukommelsen (som ved tildeling af vagter).
        var candidates = (await userRepository.GetAllAsync(cancellationToken))
            .Where(u => u.IsActive && !memberIds.Contains(u.Id))
            .Where(u => string.IsNullOrEmpty(text)
                        || u.DisplayName.Contains(text, StringComparison.CurrentCultureIgnoreCase)
                        || u.UserName.Contains(text, StringComparison.OrdinalIgnoreCase))
            .OrderBy(u => u.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        return new GroupMembersOverviewDto
        {
            Group = group,
            Members = members,
            Candidates = candidates.Take(MaxCandidates).ToList(),
            CandidateTotal = candidates.Count
        };
    }

    public async Task<AddGroupMembersResultDto> AddMembersAsync(Guid groupId, IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken = default)
    {
        if (await groupRepository.GetByIdAsync(groupId, cancellationToken) is null)
        {
            return new AddGroupMembersResultDto { GroupFound = false };
        }

        // Kun aktive brugere kan tilføjes, uanset hvad en manipuleret formular sender.
        var wanted = userIds.ToHashSet();
        var active = (await userRepository.GetAllAsync(cancellationToken))
            .Where(u => u.IsActive && wanted.Contains(u.Id))
            .Select(u => u.Id)
            .ToList();

        return new AddGroupMembersResultDto
        {
            GroupFound = true,
            Added = await groupRepository.AddMembersAsync(groupId, active, cancellationToken)
        };
    }
}
