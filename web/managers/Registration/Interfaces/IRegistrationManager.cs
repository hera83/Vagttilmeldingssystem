using web.Managers.Registration.Dtos;
using web.Repositories.Groups.Dtos;

namespace web.Managers.Registration.Interfaces;

public interface IRegistrationManager
{
    /// <summary>Er der åbent for, at forældre selv kan oprette en bruger på login-siden?</summary>
    Task<bool> IsOpenAsync(CancellationToken cancellationToken = default);

    /// <summary>Status til administratorens panel på Brugere: åben/lukket, hvornår det sidst blev ændret, og antal grupper.</summary>
    Task<RegistrationStatusDto> GetStatusAsync(CancellationToken cancellationToken = default);

    /// <summary>Åbner eller lukker for selvoprettelse og returnerer den nye status.</summary>
    Task<RegistrationStatusDto> SetOpenAsync(bool open, CancellationToken cancellationToken = default);

    /// <summary>Alle grupper, som den nye bruger kan vælge.</summary>
    Task<List<GroupDto>> GetGroupOptionsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Opretter en aktiv bruger uden admin-rettighed med profil og grupper, når der er åbent.
    /// <c>Closed</c>, <c>NoValidGroups</c> eller <c>UserNameTaken</c>, uden at noget oprettes, ellers <c>Success</c> med brugeren.
    /// </summary>
    Task<RegisterResultDto> RegisterAsync(RegisterUserDto dto, CancellationToken cancellationToken = default);
}
