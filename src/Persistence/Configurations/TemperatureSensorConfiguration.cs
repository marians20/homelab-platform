using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Persistence.Entities;

namespace Persistence.Configurations;

internal sealed class TemperatureSensorConfiguration : IEntityTypeConfiguration<TemperatureSensor>
{
    public void Configure(EntityTypeBuilder<TemperatureSensor> builder)
    {
        builder.HasKey(s => s.Id);

        builder.Property(s => s.LogicalId).HasMaxLength(255);
        builder.Property(s => s.EntityId).HasMaxLength(255);
        builder.Property(s => s.Name).HasMaxLength(255);
        builder.Property(s => s.Area).HasMaxLength(255);
        builder.Property(s => s.Unit).HasMaxLength(32);

        builder.HasIndex(s => s.LogicalId).IsUnique();
        builder.HasIndex(s => s.EntityId).IsUnique();
    }
}
