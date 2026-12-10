using web.Managers.Groups.Dtos;

namespace web.Managers.Groups.Interfaces;

public interface IGroupManager
{
    /// <summary>Gruppens medlemmer og de brugere, der kan tilføjes (søgning på navn eller e-mail). null, hvis gruppen ikke findes.</summary>
    Task<GroupMembersOverviewDto?> GetMembersOverviewAsync(Guid groupId, string? search, CancellationToken cancellationToken = default);

    /// <summary>Tilføjer flere brugere ad gangen. Kun aktive brugere, der findes, tilføjes.</summary>
    Task<AddGroupMembersResultDto> AddMembersAsync(Guid groupId, IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken = default);
}
