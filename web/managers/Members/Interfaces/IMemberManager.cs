using web.Managers.Members.Dtos;
using web.Repositories.Groups.Dtos;
using web.Repositories.Profiles.Dtos;
using web.Repositories.Users.Dtos;

namespace web.Managers.Members.Interfaces;

public interface IMemberManager
{
    Task<List<MemberDto>> GetMembersAsync(CancellationToken cancellationToken = default);

    Task<MemberDetailsDto?> GetMemberAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gemmer brugerens egen profil og grupper med barnets navn ved hver (præcis de valgte; mindst én skal findes) og giver
    /// brugeren samme navn som profilens fulde navn, så forsiden, menuen, administratorens lister og mails viser det.
    /// NoValidGroups, hvis ingen af grupperne findes; så gemmes intet.
    /// </summary>
    Task<SaveMemberProfileResultDto> SaveProfileAsync(Guid userId, SaveProfileDto dto, IEnumerable<SetUserGroupDto> groups, CancellationToken cancellationToken = default);

    /// <summary>
    /// Administratoren retter en bruger: e-mail (brugernavn), navn, administrator og aktiv. Har brugeren en profil,
    /// får profilens fulde navn samme navn.
    /// </summary>
    Task<UpdateMemberResultDto> UpdateMemberAsync(Guid userId, string userName, UpdateUserDto dto, CancellationToken cancellationToken = default);

    /// <summary>Sletter brugeren (og profilen), men kun hvis brugeren aldrig har haft vagter.</summary>
    Task<DeleteMemberResult> DeleteMemberAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Anonymiserer brugeren (GDPR) i stedet for at slette: profil, push-abonnementer, ventende beskeder og links slettes,
    /// og brugeren bliver til "Slettet bruger …" uden login. Vagthistorikken bevares. Kan køres igen, hvis den stopper halvvejs.
    /// </summary>
    Task<AnonymizeMemberResult> AnonymizeMemberAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Alt om brugeren til dataudtræk (GDPR art. 15), eller null.</summary>
    Task<MemberDataExportDto?> ExportMemberAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Alle grupper (til afkrydsning, når en bruger oprettes eller rettes, og på Min profil).</summary>
    Task<List<GroupDto>> GetGroupOptionsAsync(CancellationToken cancellationToken = default);

    /// <summary>De grupper, brugeren er medlem af, med barnets navn ved hver (til formularerne).</summary>
    Task<List<UserGroupDto>> GetUserGroupsAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gør brugeren til medlem af præcis disse grupper med barnets navn ved hver (tomt = mangler; så er profilen ikke udfyldt).
    /// Ukendte grupper ignoreres.
    /// </summary>
    Task SetGroupsAsync(Guid userId, IEnumerable<SetUserGroupDto> groups, CancellationToken cancellationToken = default);
}
