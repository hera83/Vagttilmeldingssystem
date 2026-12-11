using web.Managers.Members.Dtos;
using web.Managers.Members.Interfaces;
using web.Repositories.Assignments.Interfaces;
using web.Repositories.Events.Interfaces;
using web.Repositories.Groups.Dtos;
using web.Repositories.Groups.Interfaces;
using web.Repositories.Notifications.Interfaces;
using web.Repositories.PasswordTokens.Interfaces;
using web.Repositories.PushSubscriptions.Interfaces;
using web.Services.Push;
using web.Repositories.Profiles.Dtos;
using web.Repositories.Profiles.Interfaces;
using web.Repositories.Users.Dtos;
using web.Repositories.Users.Interfaces;

namespace web.Managers.Members;

public class MemberManager(
    IUserRepository userRepository,
    IProfileRepository profileRepository,
    IAssignmentRepository assignmentRepository,
    IPushSubscriptionRepository pushSubscriptionRepository,
    INotificationRepository notificationRepository,
    IPasswordTokenRepository passwordTokenRepository,
    IGroupRepository groupRepository,
    IEventRepository eventRepository,
    TimeProvider timeProvider) : IMemberManager
{
    public const int ExportNotificationLimit = 500;

    public async Task<AnonymizeMemberResult> AnonymizeMemberAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        if (await userRepository.GetByIdAsync(userId, cancellationToken) is null)
        {
            return AnonymizeMemberResult.NotFound;
        }

        // Brugeren anonymiseres til sidst: fejler et trin, kan handlingen køres igen og gøre resten færdigt.
        await profileRepository.DeleteAsync(userId, cancellationToken);
        await pushSubscriptionRepository.DeleteAllForUserAsync(userId, cancellationToken);
        await notificationRepository.DeletePendingForUserAsync(userId, cancellationToken);
        await passwordTokenRepository.DeleteUnusedForUserAsync(userId, cancellationToken);
        await groupRepository.DeleteMembershipsForUserAsync(userId, cancellationToken);
        await eventRepository.DeleteUserSelectionsAsync(userId, cancellationToken);
        await userRepository.AnonymizeAsync(userId, cancellationToken);
        return AnonymizeMemberResult.Anonymized;
    }

    public async Task<MemberDataExportDto?> ExportMemberAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await userRepository.GetByIdAsync(userId, cancellationToken);
        if (user is null)
        {
            return null;
        }

        return new MemberDataExportDto
        {
            ExportedAtUtc = timeProvider.GetUtcNow().UtcDateTime,
            User = user,
            Profile = await profileRepository.GetByUserIdAsync(userId, cancellationToken),
            EmailNotifications = await profileRepository.GetEmailNotificationsAsync(userId, cancellationToken),
            Groups = await groupRepository.GetMembershipsForUserAsync(userId, cancellationToken),
            SelectedEvents = await eventRepository.GetSelectedEventNamesForUserAsync(userId, cancellationToken),
            Assignments = await assignmentRepository.GetHistoryForUserAsync(userId, cancellationToken),
            Devices = (await pushSubscriptionRepository.GetByUserIdAsync(userId, cancellationToken)).Select(x => new MemberDeviceDto
            {
                PushService = PushEndpoints.HostOf(x.Endpoint),
                CreatedAt = x.CreatedAt,
                LastSuccessAt = x.LastSuccessAt
            }).ToList(),
            Notifications = await notificationRepository.GetForUserAsync(userId, ExportNotificationLimit, cancellationToken)
        };
    }

    public async Task<SaveMemberProfileResultDto> SaveProfileAsync(Guid userId, SaveProfileDto dto, IEnumerable<SetUserGroupDto> groups, CancellationToken cancellationToken = default)
    {
        // Mindst én gruppe er påkrævet (step 24). Findes ingen af de valgte (slettet imens eller manipuleret), gemmes intet.
        var existing = (await groupRepository.GetAllAsync(cancellationToken)).Select(x => x.Id).ToHashSet();
        var valid = groups.Where(x => existing.Contains(x.GroupId)).DistinctBy(x => x.GroupId).ToList();
        if (valid.Count == 0)
        {
            return new SaveMemberProfileResultDto { Status = SaveMemberProfileStatus.NoValidGroups };
        }

        // Grupperne (med børnene) først: profilen hentes igen bagefter, og "komplet" kræver mindst én gruppe og et barn ved hver.
        await groupRepository.SetUserGroupsAsync(userId, valid, cancellationToken);
        var profile = await profileRepository.SaveAsync(userId, dto, cancellationToken);

        // Brugerens navn og profilens fulde navn er det samme navn (FullName er påkrævet i formularen).
        if (!string.IsNullOrWhiteSpace(profile.FullName))
        {
            await userRepository.SetDisplayNameAsync(userId, profile.FullName, cancellationToken);
        }

        return new SaveMemberProfileResultDto { Status = SaveMemberProfileStatus.Saved, Profile = profile };
    }

    public async Task<UpdateMemberResultDto> UpdateMemberAsync(Guid userId, string userName, UpdateUserDto dto, CancellationToken cancellationToken = default)
    {
        // E-mailen (brugernavnet) ændres for sig, så "findes allerede" kan vises ved feltet.
        var userNameResult = await userRepository.ChangeUserNameAsync(userId, userName, cancellationToken);
        switch (userNameResult)
        {
            case ChangeUserNameResult.Taken:
                return new UpdateMemberResultDto { Status = UpdateMemberStatus.UserNameTaken };
            case ChangeUserNameResult.NotFound:
                return new UpdateMemberResultDto { Status = UpdateMemberStatus.NotFound };
        }

        var updated = await userRepository.UpdateAsync(userId, dto, cancellationToken);
        if (updated is null)
        {
            return new UpdateMemberResultDto { Status = UpdateMemberStatus.NotFound };
        }

        // Samme navn på profilen, hvis brugeren har en. Uden profil viser "Min profil" navnet herfra.
        await profileRepository.SetFullNameAsync(userId, updated.DisplayName, cancellationToken);

        return new UpdateMemberResultDto
        {
            Status = UpdateMemberStatus.Updated,
            User = updated,
            UserNameChanged = userNameResult == ChangeUserNameResult.Success
        };
    }

    public async Task<DeleteMemberResult> DeleteMemberAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        if (await assignmentRepository.AnyForUserAsync(userId, cancellationToken))
        {
            return DeleteMemberResult.HasAssignments;
        }

        return await userRepository.DeleteAsync(userId, cancellationToken) ? DeleteMemberResult.Deleted : DeleteMemberResult.NotFound;
    }

    public async Task<List<MemberDto>> GetMembersAsync(CancellationToken cancellationToken = default)
    {
        var users = await userRepository.GetAllAsync(cancellationToken);
        var complete = await profileRepository.GetCompleteUserIdsAsync(cancellationToken);
        var groups = (await groupRepository.GetMembershipsAsync(cancellationToken)).ToLookup(x => x.UserId);
        return users.Select(user => new MemberDto
        {
            User = user,
            HasCompleteProfile = complete.Contains(user.Id),
            Groups = groups[user.Id].ToList()
        }).ToList();
    }

    public async Task<MemberDetailsDto?> GetMemberAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await userRepository.GetByIdAsync(userId, cancellationToken);
        if (user is null)
        {
            return null;
        }

        return new MemberDetailsDto
        {
            User = user,
            Profile = await profileRepository.GetByUserIdAsync(userId, cancellationToken),
            Groups = await groupRepository.GetMembershipsForUserAsync(userId, cancellationToken)
        };
    }

    public Task<List<GroupDto>> GetGroupOptionsAsync(CancellationToken cancellationToken = default) =>
        groupRepository.GetAllAsync(cancellationToken);

    public Task<List<UserGroupDto>> GetUserGroupsAsync(Guid userId, CancellationToken cancellationToken = default) =>
        groupRepository.GetMembershipsForUserAsync(userId, cancellationToken);

    public async Task SetGroupsAsync(Guid userId, IEnumerable<SetUserGroupDto> groups, CancellationToken cancellationToken = default)
    {
        await groupRepository.SetUserGroupsAsync(userId, groups, cancellationToken);
    }
}
