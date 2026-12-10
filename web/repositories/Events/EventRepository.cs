using Microsoft.EntityFrameworkCore;
using web.Data;
using web.Data.Models;
using web.Repositories.Events.Dtos;
using web.Repositories.Events.Interfaces;
using web.Repositories.Events.Mappers;

namespace web.Repositories.Events;

public class EventRepository(WebDbContext dbContext) : IEventRepository
{
    public async Task<List<EventDto>> SearchAsync(EventSearchDto search, CancellationToken cancellationToken = default)
    {
        var query = dbContext.Events.AsNoTracking().Where(x => x.IsArchived == search.Archived);

        if (!string.IsNullOrWhiteSpace(search.Text))
        {
            var pattern = "%" + EscapeLike(search.Text.Trim()) + "%";
            query = query.Where(x => EF.Functions.Like(x.Name, pattern, "\\") || EF.Functions.Like(x.Location, pattern, "\\"));
        }

        // Aktive: de næste først. Arkiverede: de nyeste først.
        query = search.Archived
            ? query.OrderByDescending(x => x.StartDate).ThenBy(x => x.Name)
            : query.OrderBy(x => x.StartDate).ThenBy(x => x.Name);

        return await query.Select(EventMapper.ToDtoExpression).ToListAsync(cancellationToken);
    }

    public async Task<EventCountsDto> GetCountsAsync(CancellationToken cancellationToken = default)
    {
        var counts = await dbContext.Events.AsNoTracking()
            .GroupBy(x => x.IsArchived)
            .Select(g => new { Archived = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        return new EventCountsDto
        {
            Active = counts.FirstOrDefault(x => !x.Archived)?.Count ?? 0,
            Archived = counts.FirstOrDefault(x => x.Archived)?.Count ?? 0
        };
    }

    public Task<EventDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.Events.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(EventMapper.ToDtoExpression)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<EventDto> CreateAsync(CreateEventDto dto, CancellationToken cancellationToken = default)
    {
        var entity = dto.ToEntity();
        dbContext.Events.Add(entity);

        // Begivenheden og dens målgruppe gemmes i samme SaveChanges, så der aldrig findes en
        // begivenhed med udvalgte, uden at valget er gemt.
        await SyncAudienceAsync(entity.Id, dto.Audience, dto.GroupIds, dto.UserIds, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return entity.ToDto();
    }

    public async Task<EventDto?> UpdateAsync(Guid id, UpdateEventDto dto, CancellationToken cancellationToken = default)
    {
        var entity = await dbContext.Events.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (entity is null)
        {
            return null;
        }

        dto.ApplyTo(entity);
        await SyncAudienceAsync(entity.Id, dto.Audience, dto.GroupIds, dto.UserIds, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return entity.ToDto();
    }

    public async Task<bool> SetArchivedAsync(Guid id, bool archived, CancellationToken cancellationToken = default)
    {
        var entity = await dbContext.Events.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (entity is null)
        {
            return false;
        }

        entity.IsArchived = archived;
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default) =>
        await dbContext.Events.Where(x => x.Id == id).ExecuteDeleteAsync(cancellationToken) > 0;

    public async Task<EventAudienceDto?> GetAudienceAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var audience = await dbContext.Events.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => (EventAudience?)x.Audience)
            .FirstOrDefaultAsync(cancellationToken);
        if (audience is null)
        {
            return null;
        }

        return new EventAudienceDto
        {
            Audience = audience.Value,
            GroupIds = await dbContext.EventGroups.AsNoTracking().Where(x => x.EventId == id).Select(x => x.GroupId).ToListAsync(cancellationToken),
            UserIds = await dbContext.EventUsers.AsNoTracking().Where(x => x.EventId == id).Select(x => x.UserId).ToListAsync(cancellationToken)
        };
    }

    public async Task<List<Guid>?> GetAudienceUserIdsAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var audience = await dbContext.Events.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => (EventAudience?)x.Audience)
            .FirstOrDefaultAsync(cancellationToken);
        if (audience is null or EventAudience.Everyone)
        {
            return null;
        }

        var viaGroups =
            from eventGroup in dbContext.EventGroups.AsNoTracking()
            join member in dbContext.GroupMembers.AsNoTracking() on eventGroup.GroupId equals member.GroupId
            where eventGroup.EventId == id
            select member.UserId;
        var direct = dbContext.EventUsers.AsNoTracking().Where(x => x.EventId == id).Select(x => x.UserId);

        return await viaGroups.Union(direct).ToListAsync(cancellationToken);
    }

    public async Task<List<EventAudienceSummaryDto>> GetAudienceSummariesAsync(IReadOnlyCollection<Guid> eventIds, CancellationToken cancellationToken = default)
    {
        if (eventIds.Count == 0)
        {
            return [];
        }

        var ids = eventIds.ToList();
        var groups = await (
            from eventGroup in dbContext.EventGroups.AsNoTracking()
            join item in dbContext.Groups.AsNoTracking() on eventGroup.GroupId equals item.Id
            where ids.Contains(eventGroup.EventId)
            orderby item.Name
            select new { eventGroup.EventId, item.Name }).ToListAsync(cancellationToken);
        var users = await (
            from eventUser in dbContext.EventUsers.AsNoTracking()
            join item in dbContext.Users.AsNoTracking() on eventUser.UserId equals item.Id
            where ids.Contains(eventUser.EventId)
            orderby item.DisplayName
            select new { eventUser.EventId, item.DisplayName }).ToListAsync(cancellationToken);

        var selected = await dbContext.Events.AsNoTracking()
            .Where(x => ids.Contains(x.Id) && x.Audience == EventAudience.Selected)
            .Select(x => x.Id)
            .ToListAsync(cancellationToken);

        return selected.Select(id => new EventAudienceSummaryDto
        {
            EventId = id,
            GroupNames = groups.Where(x => x.EventId == id).Select(x => x.Name).ToList(),
            UserNames = users.Where(x => x.EventId == id).Select(x => x.DisplayName).ToList()
        }).ToList();
    }

    public Task<List<string>> GetSelectedEventNamesForUserAsync(Guid userId, CancellationToken cancellationToken = default) =>
        (from eventUser in dbContext.EventUsers.AsNoTracking()
         join item in dbContext.Events.AsNoTracking() on eventUser.EventId equals item.Id
         where eventUser.UserId == userId
         orderby item.StartDate, item.Name
         select item.Name).ToListAsync(cancellationToken);

    public Task<int> DeleteUserSelectionsAsync(Guid userId, CancellationToken cancellationToken = default) =>
        dbContext.EventUsers.Where(x => x.UserId == userId).ExecuteDeleteAsync(cancellationToken);

    /// <summary>
    /// Gør begivenhedens grupper og brugere lig med de ønskede (kun ved Selected, ellers ingen). Ukendte id'er
    /// ignoreres. Rækkerne ændres kun, hvor der er forskel, så et uændret valg ikke giver nye rækker.
    /// </summary>
    private async Task SyncAudienceAsync(Guid eventId, EventAudience audience, IEnumerable<Guid> groupIds, IEnumerable<Guid> userIds, CancellationToken cancellationToken)
    {
        var wantedGroups = new List<Guid>();
        var wantedUsers = new List<Guid>();
        if (audience == EventAudience.Selected)
        {
            var requestedGroups = groupIds.Distinct().ToList();
            var requestedUsers = userIds.Distinct().ToList();
            wantedGroups = await dbContext.Groups.AsNoTracking().Where(x => requestedGroups.Contains(x.Id)).Select(x => x.Id).ToListAsync(cancellationToken);
            wantedUsers = await dbContext.Users.AsNoTracking().Where(x => requestedUsers.Contains(x.Id)).Select(x => x.Id).ToListAsync(cancellationToken);
        }

        var existingGroups = await dbContext.EventGroups.Where(x => x.EventId == eventId).ToListAsync(cancellationToken);
        dbContext.EventGroups.RemoveRange(existingGroups.Where(x => !wantedGroups.Contains(x.GroupId)));
        dbContext.EventGroups.AddRange(wantedGroups
            .Where(id => existingGroups.All(x => x.GroupId != id))
            .Select(id => new EventGroup { EventId = eventId, GroupId = id }));

        var existingUsers = await dbContext.EventUsers.Where(x => x.EventId == eventId).ToListAsync(cancellationToken);
        dbContext.EventUsers.RemoveRange(existingUsers.Where(x => !wantedUsers.Contains(x.UserId)));
        dbContext.EventUsers.AddRange(wantedUsers
            .Where(id => existingUsers.All(x => x.UserId != id))
            .Select(id => new EventUser { EventId = eventId, UserId = id }));
    }

    private static string EscapeLike(string value) =>
        value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

    public Task<List<EventDto>> GetUpcomingAsync(DateOnly fromDate, int take, CancellationToken cancellationToken = default) =>
        dbContext.Events.AsNoTracking()
            .Where(x => !x.IsArchived && x.EndDate >= fromDate)
            .OrderBy(x => x.StartDate).ThenBy(x => x.Name)
            .Take(take)
            .Select(EventMapper.ToDtoExpression)
            .ToListAsync(cancellationToken);
}
