using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using web.Data.Models;

namespace web.Data.Configurations;

public class GroupMemberConfiguration : IEntityTypeConfiguration<GroupMember>
{
    public void Configure(EntityTypeBuilder<GroupMember> builder)
    {
        // En bruger er højst én gang medlem af samme gruppe.
        builder.HasIndex(x => new { x.GroupId, x.UserId }).IsUnique();
        builder.HasIndex(x => x.UserId);
        builder.Property(x => x.ChildName).HasMaxLength(GroupMember.ChildNameMaxLength);

        // Slettes gruppen eller brugeren, slettes medlemskaberne med (aldrig den anden part).
        builder.HasOne<Group>().WithMany().HasForeignKey(x => x.GroupId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
