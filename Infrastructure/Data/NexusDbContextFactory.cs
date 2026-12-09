using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;
namespace NEXUS_Masterpiece_Orange.Infrastructure.Data;

// EF commands build the model without starting background workers or the website.
public sealed class NexusDbContextFactory : IDesignTimeDbContextFactory<NexusDbContext>
{
    public NexusDbContext CreateDbContext(string[] args)
    {
        var configuration = new ConfigurationBuilder().SetBasePath(Directory.GetCurrentDirectory()).AddJsonFile("appsettings.json", optional: true).AddUserSecrets<NexusDbContextFactory>(optional: true).AddEnvironmentVariables().Build();
        var connection = configuration.GetConnectionString("NexusDatabase") ?? throw new InvalidOperationException("Configure the NexusDatabase connection string before running EF commands.");
        return new(new DbContextOptionsBuilder<NexusDbContext>().UseSqlServer(connection).Options);
    }
}
