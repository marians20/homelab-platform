using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Persistence.Entities;

namespace Persistence.Configurations;

internal sealed class HeatingHolidayConfiguration : IEntityTypeConfiguration<HeatingHoliday>
{
    public void Configure(EntityTypeBuilder<HeatingHoliday> builder)
    {
        builder.HasKey(h => h.Id);
        builder.Property(h => h.Name).HasMaxLength(64);
        builder.Property(h => h.Level).HasConversion<string>().HasMaxLength(32);
        builder.HasIndex(h => h.End);
    }
}
