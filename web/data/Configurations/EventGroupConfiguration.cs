using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using web.Data.Models;

namespace web.Data.Configurations;

public class EventGroupConfiguration : IEntityTypeConfiguration<EventGroup>
{
    public void Configure(EntityTypeBuilder<EventGroup> builder)
    {
        // En gruppe er højst én gang valgt på samme begivenhed.
        builder.HasIndex(x => new { x.EventId, x.GroupId }).IsUnique();
        builder.HasIndex(x => x.GroupId);

        // Slettes begivenheden eller gruppen, forsvinder valget med (aldrig den anden part).
        builder.HasOne<Event>().WithMany().HasForeignKey(x => x.EventId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Group>().WithMany().HasForeignKey(x => x.GroupId).OnDelete(DeleteBehavior.Cascade);
    }
}
