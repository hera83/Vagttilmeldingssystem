using web.Repositories.Settings.Dtos;

namespace web.Repositories.Settings.Interfaces;

public interface ISettingRepository
{
    /// <summary>Indstillingerne, eller standardværdierne (selvoprettelse lukket), hvis de aldrig er gemt.</summary>
    Task<SettingDto> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>Åbner eller lukker for selvoprettelse. Opretter rækken, hvis den ikke findes. Tidspunktet ændres kun, når værdien ændres.</summary>
    Task<SettingDto> SetRegistrationOpenAsync(bool open, CancellationToken cancellationToken = default);
}
