using web.Repositories.Groups.Dtos;

namespace web.Repositories.Groups.Interfaces;

public interface IGroupRepository
{
    /// <summary>Alle grupper sorteret efter navn, med antal medlemmer.</summary>
    Task<List<GroupDto>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<GroupDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Opretter gruppen og returnerer den, eller null, hvis navnet findes (uden forskel på store og små bogstaver).</summary>
    Task<GroupDto?> CreateAsync(CreateGroupDto dto, CancellationToken cancellationToken = default);

    Task<RenameGroupResult> RenameAsync(Guid id, string name, CancellationToken cancellationToken = default);

    /// <summary>Sletter gruppen og dens medlemskaber (ikke brugerne). false, hvis den ikke findes.</summary>
    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Gruppens medlemmer sorteret efter navn.</summary>
    Task<List<GroupMemberDto>> GetMembersAsync(Guid groupId, CancellationToken cancellationToken = default);

    /// <summary>Tilføjer de brugere, der findes og ikke allerede er medlemmer. Returnerer antal tilføjede (0, hvis gruppen ikke findes).</summary>
    Task<int> AddMembersAsync(Guid groupId, IEnumerable<Guid> userIds, CancellationToken cancellationToken = default);

    /// <summary>Fjerner medlemskabet. false, hvis brugeren ikke var medlem.</summary>
    Task<bool> RemoveMemberAsync(Guid groupId, Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Alle medlemskaber (til brugerlisten), sorteret efter gruppenavn.</summary>
    Task<List<UserGroupDto>> GetMembershipsAsync(CancellationToken cancellationToken = default);

    /// <summary>Én brugers medlemskaber sorteret efter gruppenavn.</summary>
    Task<List<UserGroupDto>> GetMembershipsForUserAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Medlemskaberne for flere brugere sorteret efter gruppenavn (deltagerlisten). Kun til admin.</summary>
    Task<List<UserGroupDto>> GetMembershipsForUsersAsync(IEnumerable<Guid> userIds, CancellationToken cancellationToken = default);

    /// <summary>Gør brugeren til medlem af præcis disse grupper (ukendte grupper ignoreres). Returnerer antal grupper efter ændringen.</summary>
    Task<int> SetUserGroupsAsync(Guid userId, IEnumerable<Guid> groupIds, CancellationToken cancellationToken = default);

    /// <summary>Fjerner alle brugerens medlemskaber (anonymisering). Returnerer antal.</summary>
    Task<int> DeleteMembershipsForUserAsync(Guid userId, CancellationToken cancellationToken = default);
}
