using Microsoft.EntityFrameworkCore;
using web.Data.Models;

namespace web.Data;

public class WebDbContext(DbContextOptions<WebDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Profile> Profiles => Set<Profile>();
    public DbSet<Event> Events => Set<Event>();
    public DbSet<Shift> Shifts => Set<Shift>();
    public DbSet<Assignment> Assignments => Set<Assignment>();
    public DbSet<PushSubscription> PushSubscriptions => Set<PushSubscription>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<PasswordToken> PasswordTokens => Set<PasswordToken>();
    public DbSet<Group> Groups => Set<Group>();
    public DbSet<GroupMember> GroupMembers => Set<GroupMember>();
    public DbSet<EventGroup> EventGroups => Set<EventGroup>();
    public DbSet<EventUser> EventUsers => Set<EventUser>();
    public DbSet<Setting> Settings => Set<Setting>();

    /// <summary>
    /// Begivenheder, som brugeren må se: dem til alle, og dem hvor brugeren er valgt som enkeltperson
    /// eller er medlem af en valgt gruppe. Medlemskab slås op i selve forespørgslen, så en ny gruppe-
    /// eller brugerændring virker med det samme. Bruges kun øverst i en forespørgsel (join eller Where).
    /// </summary>
    public IQueryable<Event> EventsVisibleTo(Guid userId) =>
        Events.Where(e =>
            e.Audience == EventAudience.Everyone ||
            EventUsers.Any(eu => eu.EventId == e.Id && eu.UserId == userId) ||
            EventGroups.Any(eg => eg.EventId == e.Id &&
                GroupMembers.Any(gm => gm.GroupId == eg.GroupId && gm.UserId == userId)));

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(WebDbContext).Assembly);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        foreach (var entry in ChangeTracker.Entries<EntityBase>())
        {
            if (entry.State == EntityState.Added) entry.Entity.CreatedAt = now;
            if (entry.State is EntityState.Added or EntityState.Modified) entry.Entity.UpdatedAt = now;
        }

        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }
}
