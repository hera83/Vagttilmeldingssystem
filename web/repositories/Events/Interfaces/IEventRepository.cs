using web.Repositories.Events.Dtos;

namespace web.Repositories.Events.Interfaces;

public interface IEventRepository
{
    Task<List<EventDto>> SearchAsync(EventSearchDto search, CancellationToken cancellationToken = default);

    Task<EventCountsDto> GetCountsAsync(CancellationToken cancellationToken = default);

    Task<EventDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<EventDto> CreateAsync(CreateEventDto dto, CancellationToken cancellationToken = default);

    Task<EventDto?> UpdateAsync(Guid id, UpdateEventDto dto, CancellationToken cancellationToken = default);

    /// <summary>Målgruppen med de valgte grupper og brugere, eller <c>null</c>, hvis begivenheden ikke findes.</summary>
    Task<EventAudienceDto?> GetAudienceAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Alle brugere, der må se begivenheden: medlemmer af de valgte grupper og de valgte enkeltbrugere (uden dubletter).
    /// <c>null</c> betyder alle brugere (målgruppen er "Alle brugere", eller begivenheden findes ikke).
    /// </summary>
    Task<List<Guid>?> GetAudienceUserIdsAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Navnene på de udvalgte grupper og brugere for de givne begivenheder. Kun begivenheder med udvalgte er med.</summary>
    Task<List<EventAudienceSummaryDto>> GetAudienceSummariesAsync(IReadOnlyCollection<Guid> eventIds, CancellationToken cancellationToken = default);

    /// <summary>Navnene på de begivenheder, brugeren er valgt til som enkeltperson (dataudtræk).</summary>
    Task<List<string>> GetSelectedEventNamesForUserAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Fjerner brugeren som enkeltvalgt på alle begivenheder (anonymisering). Antal rækker.</summary>
    Task<int> DeleteUserSelectionsAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<bool> SetArchivedAsync(Guid id, bool archived, CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Ikke-arkiverede begivenheder, der ikke er slut før fromDate, de næste først.</summary>
    Task<List<EventDto>> GetUpcomingAsync(DateOnly fromDate, int take, CancellationToken cancellationToken = default);
}
