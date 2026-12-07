using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Persistence;

/// <summary>
/// Lets <c>dotnet ef migrations add</c> build the model without starting an application. Creating a migration
/// does not connect, so the connection string only has to be well formed.
/// </summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<HomelabDbContext>
{
    public HomelabDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<HomelabDbContext>();
        ServiceCollectionExtensions.Configure(options, "Host=localhost;Database=homelab");
        return new HomelabDbContext(options.Options);
    }
}
