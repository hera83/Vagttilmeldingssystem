using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using web.Data.Models;

namespace web.Data.Configurations;

public class GroupConfiguration : IEntityTypeConfiguration<Group>
{
    public void Configure(EntityTypeBuilder<Group> builder)
    {
        // NOCASE: gruppenavne er unikke uden forskel på store og små bogstaver ("6a" og "6A" er samme gruppe).
        builder.Property(x => x.Name).HasMaxLength(50).UseCollation("NOCASE");
        builder.HasIndex(x => x.Name).IsUnique();
    }
}
