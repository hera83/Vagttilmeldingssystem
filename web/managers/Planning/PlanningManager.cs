using web.Data.Models;
using web.Extensions;
using web.Infrastructure.Notifications;
using web.Infrastructure.Realtime;
using web.Managers.Planning.Dtos;
using web.Managers.Planning.Interfaces;
using web.Repositories.Assignments.Interfaces;
using web.Repositories.Events.Dtos;
using web.Repositories.Events.Interfaces;
using web.Repositories.Groups.Dtos;
using web.Repositories.Groups.Interfaces;
using web.Repositories.Profiles.Interfaces;
using web.Repositories.Shifts.Dtos;
using web.Repositories.Shifts.Interfaces;
using web.Repositories.Users.Interfaces;

namespace web.Managers.Planning;

public class PlanningManager(
    IEventRepository eventRepository,
    IShiftRepository shiftRepository,
    IAssignmentRepository assignmentRepository,
    IProfileRepository profileRepository,
    IGroupRepository groupRepository,
    IUserRepository userRepository,
    IShiftUpdatesNotifier notifier,
    NotificationSignal notificationSignal) : IPlanningManager
{
    public Task<EventDto?> GetEventAsync(Guid eventId, CancellationToken cancellationToken = default) =>
        eventRepository.GetByIdAsync(eventId, cancellationToken);

    public async Task<List<EventListItemDto>> SearchEventsAsync(EventSearchDto search, CancellationToken cancellationToken = default)
    {
        var events = await eventRepository.SearchAsync(search, cancellationToken);
        var counts = (await shiftRepository.GetStatusCountsAsync(events.Select(x => x.Id), cancellationToken))
            .ToDictionary(x => x.EventId);
        var audiences = (await eventRepository.GetAudienceSummariesAsync(events.Select(x => x.Id).ToList(), cancellationToken))
            .ToDictionary(x => x.EventId);
        return events.Select(x => new EventListItemDto
        {
            Event = x,
            DraftCount = counts.GetValueOrDefault(x.Id)?.DraftCount ?? 0,
            OpenCount = counts.GetValueOrDefault(x.Id)?.OpenCount ?? 0,
            Audience = audiences.GetValueOrDefault(x.Id)
        }).ToList();
    }

    public async Task<EventAudienceOptionsDto> GetAudienceOptionsAsync(CancellationToken cancellationToken = default) => new()
    {
        Groups = await groupRepository.GetAllAsync(cancellationToken),
        Users = (await userRepository.GetAllAsync(cancellationToken))
            .Where(x => x.IsActive)
            .OrderBy(x => x.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .Select(x => new EventAudienceUserOptionDto { Id = x.Id, DisplayName = x.DisplayName, UserName = x.UserName })
            .ToList()
    };

    public Task<EventDto> CreateEventAsync(CreateEventDto dto, CancellationToken cancellationToken = default) =>
        // En ny begivenhed har ingen vagter, så der er ingen åbne sider at give besked.
        eventRepository.CreateAsync(dto, cancellationToken);

    public async Task<EventDto?> UpdateEventAsync(Guid eventId, UpdateEventDto dto, CancellationToken cancellationToken = default)
    {
        // Målgruppen før og efter: null = alle brugere. Kun en ændring af, hvem der må se begivenheden, giver et signal.
        var before = await eventRepository.GetAudienceUserIdsAsync(eventId, cancellationToken);
        var updated = await eventRepository.UpdateAsync(eventId, dto, cancellationToken);
        if (updated is null)
        {
            return null;
        }

        var after = await eventRepository.GetAudienceUserIdsAsync(eventId, cancellationToken);
        var changed = (before is null) != (after is null) || (before is not null && after is not null && !before.ToHashSet().SetEquals(after));
        if (changed && !updated.IsArchived)
        {
            var open = (await shiftRepository.GetByEventIdAsync(eventId, cancellationToken: cancellationToken))
                .Where(x => x.Status == ShiftStatus.Open)
                .Select(x => x.Id)
                .ToList();
            if (open.Count > 0)
            {
                // Dem, der fik adgang, skal se vagterne, og dem, der mistede den, skal ikke længere se dem.
                // Der sendes ingen ny push eller e-mail: kun frigivelsen giver beskeder.
                await notifier.PublishAsync(new ShiftUpdate
                {
                    EventId = eventId,
                    ShiftIds = open,
                    IsPublic = true,
                    AlsoNotifyEveryone = before is null,
                    AlsoNotifyUserIds = before ?? []
                }, cancellationToken);
            }
        }

        return updated;
    }

    public async Task<OpenShiftsResultDto> OpenShiftsAsync(Guid eventId, IReadOnlyCollection<Guid> shiftIds, Guid openedByUserId, CancellationToken cancellationToken = default)
    {
        var item = await eventRepository.GetByIdAsync(eventId, cancellationToken);
        if (item is null)
        {
            return new OpenShiftsResultDto { Result = PlanningResult.EventNotFound };
        }

        if (item.IsArchived)
        {
            return new OpenShiftsResultDto { Result = PlanningResult.EventArchived };
        }

        var opened = await shiftRepository.OpenAsync(eventId, shiftIds, openedByUserId, cancellationToken);
        if (opened.Count > 0)
        {
            // Efter commit: alle åbne sider får besked på samme tid (krav K12).
            await notifier.PublishAsync(new ShiftUpdate { EventId = eventId, ShiftIds = opened, IsPublic = true, Opened = true }, cancellationToken);
            // Push til lukkede apps: NotificationWorker finder frigivelsen og lægger beskeder i køen (step 10).
            notificationSignal.Notify();
        }

        return new OpenShiftsResultDto { Result = PlanningResult.Success, OpenedShiftIds = opened };
    }

    public async Task<EventOverviewDto?> GetEventOverviewAsync(Guid eventId, ShiftStatus? statusFilter = null, CancellationToken cancellationToken = default)
    {
        var item = await eventRepository.GetByIdAsync(eventId, cancellationToken);
        if (item is null)
        {
            return null;
        }

        var shifts = await shiftRepository.GetByEventIdAsync(eventId, cancellationToken: cancellationToken);
        return new EventOverviewDto
        {
            Event = item,
            Audience = (await eventRepository.GetAudienceSummariesAsync([eventId], cancellationToken)).FirstOrDefault(),
            Shifts = statusFilter is null ? shifts : shifts.Where(x => x.Status == statusFilter).ToList(),
            DraftCount = shifts.Count(x => x.Status == ShiftStatus.Draft),
            OpenCount = shifts.Count(x => x.Status == ShiftStatus.Open),
            TakenCounts = await assignmentRepository.GetActiveCountsAsync(shifts.Select(x => x.Id), cancellationToken)
        };
    }

    public async Task<ShiftEditorDto?> GetShiftEditorAsync(Guid shiftId, CancellationToken cancellationToken = default)
    {
        var shift = await shiftRepository.GetByIdAsync(shiftId, cancellationToken);
        if (shift is null)
        {
            return null;
        }

        var item = await eventRepository.GetByIdAsync(shift.EventId, cancellationToken);
        return item is null ? null : new ShiftEditorDto { Event = item, Shift = shift };
    }

    public async Task<PlanningResult> CreateShiftAsync(Guid eventId, CreateShiftDto dto, CancellationToken cancellationToken = default)
    {
        var item = await eventRepository.GetByIdAsync(eventId, cancellationToken);
        if (item is null)
        {
            return PlanningResult.EventNotFound;
        }

        if (!IsWithinPeriod(item, dto.StartUtc))
        {
            return PlanningResult.OutsideEventPeriod;
        }

        var created = await shiftRepository.CreateAsync(eventId, dto, cancellationToken);
        await notifier.PublishAsync(new ShiftUpdate { EventId = eventId, ShiftIds = [created.Id], IsPublic = false }, cancellationToken);
        return PlanningResult.Success;
    }

    public async Task<PlanningResult> UpdateShiftAsync(Guid shiftId, UpdateShiftDto dto, CancellationToken cancellationToken = default)
    {
        var editor = await GetShiftEditorAsync(shiftId, cancellationToken);
        if (editor is null)
        {
            return PlanningResult.ShiftNotFound;
        }

        if (!IsWithinPeriod(editor.Event, dto.StartUtc))
        {
            return PlanningResult.OutsideEventPeriod;
        }

        var result = await shiftRepository.UpdateAsync(shiftId, dto, cancellationToken);
        if (result.Status == ShiftChangeStatus.Success)
        {
            // Tid/kapacitet ændret: åbne sider og de personer, der er på vagten, får besked.
            var people = await assignmentRepository.GetActiveByShiftAsync(shiftId, cancellationToken);
            await notifier.PublishAsync(new ShiftUpdate
            {
                EventId = editor.Event.Id,
                ShiftIds = [shiftId],
                IsPublic = editor.Shift.Status == ShiftStatus.Open,
                AffectedUserIds = people.Select(x => x.UserId).ToList()
            }, cancellationToken);
        }

        return result.Status switch
        {
            ShiftChangeStatus.Success => PlanningResult.Success,
            ShiftChangeStatus.CapacityBelowTaken => PlanningResult.CapacityBelowTaken,
            _ => PlanningResult.ShiftNotFound
        };
    }

    public async Task<PlanningResult> DeleteShiftAsync(Guid shiftId, CancellationToken cancellationToken = default)
    {
        var shift = await shiftRepository.GetByIdAsync(shiftId, cancellationToken);
        var result = await shiftRepository.DeleteAsync(shiftId, cancellationToken);
        if (result.Status == ShiftChangeStatus.Success && shift is not null)
        {
            await notifier.PublishAsync(new ShiftUpdate
            {
                EventId = shift.EventId,
                ShiftIds = [shiftId],
                IsPublic = shift.Status == ShiftStatus.Open
            }, cancellationToken);
        }

        return result.Status switch
        {
            ShiftChangeStatus.Success => PlanningResult.Success,
            ShiftChangeStatus.HasActiveAssignments => PlanningResult.ShiftHasAssignments,
            _ => PlanningResult.ShiftNotFound
        };
    }

    public async Task<PlanningResult> DeleteEventAsync(Guid eventId, CancellationToken cancellationToken = default)
    {
        if (await shiftRepository.AnyForEventAsync(eventId, cancellationToken))
        {
            return PlanningResult.EventHasShifts;
        }

        return await eventRepository.DeleteAsync(eventId, cancellationToken) ? PlanningResult.Success : PlanningResult.EventNotFound;
    }

    // Børnene i begivenhedens grupper. Er der ingen (begivenhed til alle, eller deltageren er valgt enkeltvis), alle børnene.
    private static List<ParticipantChildDto> ChildrenInEvent(IEnumerable<UserGroupDto> memberships, HashSet<Guid> eventGroupIds)
    {
        var all = memberships.ToList();
        var inEvent = all.Where(x => eventGroupIds.Contains(x.GroupId)).ToList();
        return (inEvent.Count > 0 ? inEvent : all)
            .Select(x => new ParticipantChildDto { GroupName = x.GroupName, ChildName = x.ChildName })
            .ToList();
    }

    // Vagten skal starte på en dag (dansk tid) inden for begivenhedens periode.
    private static bool IsWithinPeriod(EventDto item, DateTime startUtc)
    {
        var startDate = DateOnly.FromDateTime(startUtc.ToDanishTime());
        return startDate >= item.StartDate && startDate <= item.EndDate;
    }

    public async Task<ParticipantListDto?> GetParticipantsAsync(Guid eventId, CancellationToken cancellationToken = default)
    {
        var item = await eventRepository.GetByIdAsync(eventId, cancellationToken);
        if (item is null)
        {
            return null;
        }

        var participants = await assignmentRepository.GetActiveForEventAsync(eventId, cancellationToken);
        var profiles = await profileRepository.GetByUserIdsAsync(participants.Select(x => x.UserId), cancellationToken);
        var groups = (await groupRepository.GetMembershipsForUsersAsync(participants.Select(x => x.UserId), cancellationToken))
            .ToLookup(x => x.UserId);

        // Kun til udvalgte grupper: børnene i begivenhedens grupper (truffet af brugeren i step 27).
        var eventGroupIds = item.Audience == EventAudience.Selected
            ? (await eventRepository.GetAudienceAsync(eventId, cancellationToken))?.GroupIds.ToHashSet() ?? []
            : [];
        return new ParticipantListDto
        {
            Event = item,
            Rows = participants.Select(x =>
            {
                var profile = profiles.GetValueOrDefault(x.UserId);
                return new ParticipantRowDto
                {
                    ShiftTitle = x.ShiftTitle,
                    StartUtc = x.StartUtc,
                    EndUtc = x.EndUtc,
                    Name = string.IsNullOrWhiteSpace(profile?.FullName) ? x.DisplayName : profile.FullName,
                    Email = x.UserName,
                    Phone = profile?.Phone ?? string.Empty,
                    ShirtSize = profile?.ShirtSize ?? string.Empty,
                    DrinkTickets = profile?.DrinkTickets,
                    TivoliSheets = profile?.TivoliSheets,
                    Children = ChildrenInEvent(groups[x.UserId], eventGroupIds),
                    Source = x.Source
                };
            }).ToList()
        };
    }
}
