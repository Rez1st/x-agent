using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using XAgent.Infrastructure.Options;

namespace XAgent.Infrastructure.Persistence;

public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<XAgentDbContext>
{
    public XAgentDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<XAgentDbContext>()
            .UseSqlite(SqliteStorage.EnsureFolder(StorageOptions.DefaultConnectionString))
            .Options;

        return new XAgentDbContext(options);
    }
}
