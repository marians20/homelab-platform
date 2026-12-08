using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Persistence.Entities;

namespace Persistence.Configurations;

internal sealed class HeatingSwitchPointConfiguration : IEntityTypeConfiguration<HeatingSwitchPoint>
{
    public void Configure(EntityTypeBuilder<HeatingSwitchPoint> builder)
    {
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Level).HasConversion<string>().HasMaxLength(32);
    }
}
