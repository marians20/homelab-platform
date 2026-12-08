using Microsoft.EntityFrameworkCore;
using Persistence.Entities;

namespace Persistence;

/// <summary>The platform's Postgres database. Tables and columns are snake_case.</summary>
public sealed class HomelabDbContext(DbContextOptions<HomelabDbContext> options) : DbContext(options)
{
    public DbSet<TemperatureSensor> TemperatureSensors => Set<TemperatureSensor>();

    public DbSet<Actuator> Actuators => Set<Actuator>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(HomelabDbContext).Assembly);
}
