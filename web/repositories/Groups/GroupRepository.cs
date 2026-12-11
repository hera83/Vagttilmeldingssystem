using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using web.Data;
using web.Data.Models;
using web.Repositories.Groups.Dtos;
using web.Repositories.Groups.Interfaces;
using web.Repositories.Groups.Mappers;

namespace web.Repositories.Groups;

public class GroupRepository(WebDbContext dbContext) : IGroupRepository
{
    // Medlemstallet læses i samme forespørgsel (som ShiftRepository tæller tildelinger).
    private IQueryable<GroupDto> Projected() =>
        dbContext.Groups.AsNoTracking().Select(x => new GroupDto
        {
            Id = x.Id,
            Name = x.Name,
            MemberCount = dbContext.GroupMembers.Count(m => m.GroupId == x.Id),
            EventCount = dbContext.EventGroups.Count(e => e.GroupId == x.Id),
            CreatedAt = x.CreatedAt
        });

    public Task<List<GroupDto>> GetAllAsync(CancellationToken cancellationToken = default) =>
        Projected().OrderBy(x => x.Name).ToListAsync(cancellationToken);

    public Task<GroupDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Projected().Where(x => x.Id == id).FirstOrDefaultAsync(cancellationToken);

    public async Task<GroupDto?> CreateAsync(CreateGroupDto dto, CancellationToken cancellationToken = default)
    {
        var entity = dto.ToEntity();
        if (await dbContext.Groups.AnyAsync(x => x.Name == entity.Name, cancellationToken))
        {
            return null;
        }

        dbContext.Groups.Add(entity);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsConstraintViolation(ex))
        {
            // Sikkerhedsnet: en anden administrator oprettede samme navn lige før.
            dbContext.ChangeTracker.Clear();
            return null;
        }

        return await GetByIdAsync(entity.Id, cancellationToken);
    }

    public async Task<RenameGroupResult> RenameAsync(Guid id, string name, CancellationToken cancellationToken = default)
    {
        var trimmed = name.Trim();
        var entity = await dbContext.Groups.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (entity is null)
        {
            return RenameGroupResult.NotFound;
        }

        if (await dbContext.Groups.AnyAsync(x => x.Id != id && x.Name == trimmed, cancellationToken))
        {
            return RenameGroupResult.Taken;
        }

        entity.Name = trimmed;
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsConstraintViolation(ex))
        {
            dbContext.ChangeTracker.Clear();
            return RenameGroupResult.Taken;
        }

        return RenameGroupResult.Success;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default) =>
        await dbContext.Groups.Where(x => x.Id == id).ExecuteDeleteAsync(cancellationToken) > 0;

    public Task<List<GroupMemberDto>> GetMembersAsync(Guid groupId, CancellationToken cancellationToken = default) =>
        (from m in dbContext.GroupMembers.AsNoTracking()
         join u in dbContext.Users on m.UserId equals u.Id
         where m.GroupId == groupId
         orderby u.DisplayName, u.UserName
         select new GroupMemberDto
         {
             UserId = u.Id,
             DisplayName = u.DisplayName,
             UserName = u.UserName,
             IsActive = u.IsActive,
             ChildName = m.ChildName
         }).ToListAsync(cancellationToken);

    public async Task<int> AddMembersAsync(Guid groupId, IEnumerable<Guid> userIds, CancellationToken cancellationToken = default)
    {
        var ids = userIds.Distinct().ToList();
        if (ids.Count == 0 || !await dbContext.Groups.AnyAsync(x => x.Id == groupId, cancellationToken))
        {
            return 0;
        }

        // Medlemmerne får intet barn: forælderen skriver navnet på Min profil (profilen er ikke udfyldt imens).
        // Andet forsøg, hvis en anden administrator tilføjede de samme brugere lige imellem (det unikke index slog til).
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var existingUsers = await dbContext.Users.Where(u => ids.Contains(u.Id)).Select(u => u.Id).ToListAsync(cancellationToken);
            var already = await dbContext.GroupMembers
                .Where(m => m.GroupId == groupId && ids.Contains(m.UserId))
                .Select(m => m.UserId)
                .ToListAsync(cancellationToken);
            var toAdd = existingUsers.Except(already).ToList();
            if (toAdd.Count == 0)
            {
                return 0;
            }

            dbContext.GroupMembers.AddRange(toAdd.Select(userId => new GroupMember { GroupId = groupId, UserId = userId }));
            try
            {
                await dbContext.SaveChangesAsync(cancellationToken);
                return toAdd.Count;
            }
            catch (DbUpdateException ex) when (IsConstraintViolation(ex))
            {
                dbContext.ChangeTracker.Clear();
            }
        }

        return 0;
    }

    public async Task<bool> RemoveMemberAsync(Guid groupId, Guid userId, CancellationToken cancellationToken = default) =>
        await dbContext.GroupMembers.Where(m => m.GroupId == groupId && m.UserId == userId).ExecuteDeleteAsync(cancellationToken) > 0;

    public Task<List<UserGroupDto>> GetMembershipsAsync(CancellationToken cancellationToken = default) =>
        Memberships().ToListAsync(cancellationToken);

    public Task<List<UserGroupDto>> GetMembershipsForUserAsync(Guid userId, CancellationToken cancellationToken = default) =>
        Memberships().Where(x => x.UserId == userId).ToListAsync(cancellationToken);

    public async Task<List<UserGroupDto>> GetMembershipsForUsersAsync(IEnumerable<Guid> userIds, CancellationToken cancellationToken = default)
    {
        var ids = userIds.Distinct().ToList();
        return await Memberships().Where(x => ids.Contains(x.UserId)).ToListAsync(cancellationToken);
    }

    private IQueryable<UserGroupDto> Memberships() =>
        from m in dbContext.GroupMembers.AsNoTracking()
        join g in dbContext.Groups on m.GroupId equals g.Id
        orderby g.Name
        select new UserGroupDto { UserId = m.UserId, GroupId = g.Id, GroupName = g.Name, ChildName = m.ChildName };

    public async Task<int> SetUserGroupsAsync(Guid userId, IEnumerable<SetUserGroupDto> groups, CancellationToken cancellationToken = default)
    {
        // Samme gruppe to gange: den første tæller. Barnets navn trimmes og afkortes til kolonnens længde.
        var wanted = groups
            .GroupBy(x => x.GroupId)
            .ToDictionary(x => x.Key, x => ToChildName(x.First().ChildName));
        var wantedIds = wanted.Keys.ToList();

        for (var attempt = 0; attempt < 2; attempt++)
        {
            var valid = (await dbContext.Groups.Where(g => wantedIds.Contains(g.Id)).Select(g => g.Id).ToListAsync(cancellationToken)).ToHashSet();
            var current = await dbContext.GroupMembers.Where(m => m.UserId == userId).ToListAsync(cancellationToken);

            dbContext.GroupMembers.RemoveRange(current.Where(m => !valid.Contains(m.GroupId)));
            foreach (var member in current.Where(m => valid.Contains(m.GroupId)))
            {
                member.ChildName = wanted[member.GroupId];
            }

            var currentIds = current.Select(m => m.GroupId).ToHashSet();
            dbContext.GroupMembers.AddRange(valid.Where(id => !currentIds.Contains(id))
                .Select(id => new GroupMember { GroupId = id, UserId = userId, ChildName = wanted[id] }));

            try
            {
                await dbContext.SaveChangesAsync(cancellationToken);
                return valid.Count;
            }
            catch (DbUpdateException ex) when (IsConstraintViolation(ex))
            {
                dbContext.ChangeTracker.Clear();
            }
        }

        return 0;
    }

    public async Task<int> DeleteMembershipsForUserAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await dbContext.GroupMembers.Where(m => m.UserId == userId).ExecuteDeleteAsync(cancellationToken);

    private static string ToChildName(string? value)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        return trimmed.Length > GroupMember.ChildNameMaxLength ? trimmed[..GroupMember.ChildNameMaxLength].TrimEnd() : trimmed;
    }

    private static bool IsConstraintViolation(DbUpdateException ex) => ex.InnerException is SqliteException { SqliteErrorCode: 19 };
}
