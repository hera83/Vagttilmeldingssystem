using Microsoft.Extensions.DependencyInjection;
using web.Data;
using web.Data.Models;
using web.Repositories.Events.Dtos;
using web.Repositories.Groups.Dtos;
using web.Repositories.Groups.Interfaces;
using web.Repositories.Events.Interfaces;
using web.Repositories.Shifts.Dtos;
using web.Repositories.Shifts.Interfaces;

namespace web.Tests.Infrastructure;

/// <summary>Opretter testdata direkte via repositories/DbContext (hurtigere end via siderne).</summary>
public static class TestData
{
    public static Task<EventDto> CreateEventAsync(this WebAppFactory factory, DateOnly? date = null, bool archived = false) =>
        factory.WithServiceAsync<IEventRepository, EventDto>(async r =>
        {
            var day = date ?? DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30));
            var created = await r.CreateAsync(new CreateEventDto { Name = $"Fest {Guid.NewGuid():N}", Location = "Skolen", StartDate = day, EndDate = day });
            if (archived)
            {
                await r.SetArchivedAsync(created.Id, true);
            }

            return created;
        });

    public static Task<ShiftDto> CreateShiftAsync(this WebAppFactory factory, Guid eventId, int capacity, DateTime? startUtc = null, string? title = null) =>
        factory.WithServiceAsync<IShiftRepository, ShiftDto>(r =>
        {
            var start = startUtc ?? DateTime.UtcNow.Date.AddDays(30).AddHours(15);
            return r.CreateAsync(eventId, new CreateShiftDto
            {
                Title = title ?? $"Vagt {Guid.NewGuid():N}"[..12],
                StartUtc = start,
                EndUtc = start.AddHours(2),
                Capacity = capacity
            });
        });

    /// <summary>Sætter vagter til Open direkte i databasen (frigivelsen kommer i step 06).</summary>
    public static async Task OpenShiftsAsync(this WebAppFactory factory, params Guid[] shiftIds)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WebDbContext>();
        foreach (var shift in db.Shifts.Where(s => shiftIds.Contains(s.Id)))
        {
            shift.Status = ShiftStatus.Open;
        }

        await db.SaveChangesAsync();
    }

    /// <summary>Navnet på den gruppe, <see cref="CompleteProfileAsync"/> gør brugerne til medlem af.</summary>
    public const string TestGroupName = "Testgruppe";

    /// <summary>Id'et på <see cref="TestGroupName"/> i fabrikkens database (oprettes første gang).</summary>
    public static async Task<Guid> TestGroupIdAsync(this WebAppFactory factory) =>
        (await factory.GetOrCreateGroupAsync(TestGroupName)).Id;

    /// <summary>Henter gruppen med navnet, eller opretter den.</summary>
    public static Task<GroupDto> GetOrCreateGroupAsync(this WebAppFactory factory, string name) =>
        factory.WithServiceAsync<IGroupRepository, GroupDto>(async r =>
            await r.CreateAsync(new CreateGroupDto { Name = name })
            ?? (await r.GetAllAsync()).Single(g => string.Equals(g.Name, name, StringComparison.OrdinalIgnoreCase)));

    /// <summary>
    /// Giver brugeren en komplet profil (krav for tilmelding): alle felter og medlemskab af <see cref="TestGroupName"/>.
    /// Brugerens andre grupper bevares, og alle grupper uden barnets navn får "Test Barn" (step 27).
    /// </summary>
    public static async Task CompleteProfileAsync(this WebAppFactory factory, Guid userId)
    {
        var groupId = await factory.TestGroupIdAsync();
        await factory.WithServiceAsync<IGroupRepository, int>(async r =>
        {
            var current = await r.GetMembershipsForUserAsync(userId);
            var groups = current
                .Select(x => new SetUserGroupDto { GroupId = x.GroupId, ChildName = x.ChildName == "" ? "Test Barn" : x.ChildName })
                .ToList();
            if (groups.All(x => x.GroupId != groupId))
            {
                groups.Add(new SetUserGroupDto { GroupId = groupId, ChildName = "Test Barn" });
            }

            return await r.SetUserGroupsAsync(userId, groups);
        });
        await factory.WithServiceAsync<web.Repositories.Profiles.Interfaces.IProfileRepository, web.Repositories.Profiles.Dtos.ProfileDto>(r =>
            r.SaveAsync(userId, new web.Repositories.Profiles.Dtos.SaveProfileDto
            {
                FullName = "Test Forælder", Address = "Skolevej 1", Phone = "12345678", ShirtSize = "M",
                DrinkTickets = 2, TivoliSheets = 1
            }));
    }

    /// <summary>
    /// Gør brugerne til medlemmer af gruppen med barnets navn "Test Barn" og bevarer deres andre grupper, så en komplet
    /// profil forbliver komplet (AddMembersAsync tilføjer uden barn, step 27).
    /// </summary>
    public static async Task AddMembersWithChildAsync(this WebAppFactory factory, Guid groupId, params Guid[] userIds)
    {
        foreach (var userId in userIds)
        {
            await factory.WithServiceAsync<IGroupRepository, int>(async r =>
            {
                var groups = (await r.GetMembershipsForUserAsync(userId))
                    .Select(x => new SetUserGroupDto { GroupId = x.GroupId, ChildName = x.ChildName })
                    .Where(x => x.GroupId != groupId)
                    .Append(new SetUserGroupDto { GroupId = groupId, ChildName = "Test Barn" });
                return await r.SetUserGroupsAsync(userId, groups);
            });
        }
    }

    /// <summary>Medlemskaber med barnets navn ved hver gruppe (til SetUserGroupsAsync og SetGroupsAsync i testene).</summary>
    public static List<SetUserGroupDto> Groups(params (Guid GroupId, string ChildName)[] groups) =>
        groups.Select(x => new SetUserGroupDto { GroupId = x.GroupId, ChildName = x.ChildName }).ToList();

    /// <summary>Opretter mange brugere hurtigt (uden at hashe en rigtig adgangskode). De kan ikke logge ind.</summary>
    public static async Task<List<Guid>> CreateBulkUsersAsync(this WebAppFactory factory, int count)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WebDbContext>();
        var users = Enumerable.Range(0, count)
            .Select(i => new User { UserName = $"bulk-{Guid.NewGuid():N}@test.local", DisplayName = $"Bulk {i}", PasswordHash = "x" })
            .ToList();
        db.Users.AddRange(users);
        await db.SaveChangesAsync();
        return users.Select(u => u.Id).ToList();
    }
}
