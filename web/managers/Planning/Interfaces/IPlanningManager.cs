using web.Data.Models;
using web.Managers.Planning.Dtos;
using web.Repositories.Events.Dtos;
using web.Repositories.Shifts.Dtos;

namespace web.Managers.Planning.Interfaces;

public interface IPlanningManager
{
    Task<EventDto?> GetEventAsync(Guid eventId, CancellationToken cancellationToken = default);

    Task<List<EventListItemDto>> SearchEventsAsync(EventSearchDto search, CancellationToken cancellationToken = default);

    /// <summary>De grupper og aktive brugere, der kan vælges som målgruppe på en begivenhed (formularerne Opret og Ret begivenhed).</summary>
    Task<EventAudienceOptionsDto> GetAudienceOptionsAsync(CancellationToken cancellationToken = default);

    /// <summary>Opretter en begivenhed med målgruppe (Alle brugere eller udvalgte grupper og brugere).</summary>
    Task<EventDto> CreateEventAsync(CreateEventDto dto, CancellationToken cancellationToken = default);

    /// <summary>
    /// Retter en begivenhed og dens målgruppe, eller <c>null</c>, hvis den ikke findes. Skifter målgruppen, mens der er åbne
    /// vagter, får åbne sider besked (realtid), så vagterne kommer til eller forsvinder. Der sendes ingen ny push eller e-mail.
    /// </summary>
    Task<EventDto?> UpdateEventAsync(Guid eventId, UpdateEventDto dto, CancellationToken cancellationToken = default);

    /// <summary>Frigivelsen: åbner de valgte kladder i begivenheden for tilmelding i én transaktion.</summary>
    Task<OpenShiftsResultDto> OpenShiftsAsync(Guid eventId, IReadOnlyCollection<Guid> shiftIds, Guid openedByUserId, CancellationToken cancellationToken = default);

    Task<EventOverviewDto?> GetEventOverviewAsync(Guid eventId, ShiftStatus? statusFilter = null, CancellationToken cancellationToken = default);

    Task<ShiftEditorDto?> GetShiftEditorAsync(Guid shiftId, CancellationToken cancellationToken = default);

    Task<PlanningResult> CreateShiftAsync(Guid eventId, CreateShiftDto dto, CancellationToken cancellationToken = default);

    Task<PlanningResult> UpdateShiftAsync(Guid shiftId, UpdateShiftDto dto, CancellationToken cancellationToken = default);

    Task<PlanningResult> DeleteShiftAsync(Guid shiftId, CancellationToken cancellationToken = default);

    Task<PlanningResult> DeleteEventAsync(Guid eventId, CancellationToken cancellationToken = default);

    /// <summary>Deltagerlisten: alle aktive tildelinger i begivenheden med profilens stamdata, eller null, hvis begivenheden ikke findes. Kun admin.</summary>
    Task<ParticipantListDto?> GetParticipantsAsync(Guid eventId, CancellationToken cancellationToken = default);
}
