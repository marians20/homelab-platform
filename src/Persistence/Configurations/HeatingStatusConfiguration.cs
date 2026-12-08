using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Persistence.Entities;

namespace Persistence.Configurations;

internal sealed class HeatingStatusConfiguration : IEntityTypeConfiguration<HeatingStatus>
{
    public void Configure(EntityTypeBuilder<HeatingStatus> builder)
    {
        builder.ToTable("heating_status", t => t.HasCheckConstraint("ck_heating_status_single_row", "id = 1"));
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Reason).HasMaxLength(512);

        builder.HasData(new HeatingStatus { Id = HeatingStatus.SingletonId, Reason = "The controller has not run yet." });
    }
}
