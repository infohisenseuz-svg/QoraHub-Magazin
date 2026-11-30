using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace QoraHub.Magazin.Infrastructure;

/// <summary>Used only by `dotnet ef migrations add`. No real connection is opened.</summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<QoraHubDbContext>
{
    public QoraHubDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<QoraHubDbContext>()
            .UseNpgsql("Host=localhost;Database=qorahub_design")
            .Options;
        return new QoraHubDbContext(options, new TenantContext());
    }
}
