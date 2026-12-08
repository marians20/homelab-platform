using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Persistence.Entities;

namespace Persistence.Configurations;

internal sealed class ActuatorConfiguration : IEntityTypeConfiguration<Actuator>
{
    public void Configure(EntityTypeBuilder<Actuator> builder)
    {
        builder.HasKey(a => a.Id);

        builder.Property(a => a.LogicalId).HasMaxLength(255);
        builder.Property(a => a.EntityId).HasMaxLength(255);
        builder.Property(a => a.Name).HasMaxLength(255);
        builder.Property(a => a.Area).HasMaxLength(255);
        builder.Property(a => a.Kind).HasConversion<string>().HasMaxLength(32);

        builder.HasIndex(a => a.LogicalId).IsUnique();
        builder.HasIndex(a => a.EntityId).IsUnique();
    }
}
