using D9bolic.PlanningPoker.API.Configuration;
using Microsoft.EntityFrameworkCore;

namespace D9bolic.PlanningPoker.API.DataAccess;

public class DbContextFactory : D9bolic.EntityFramework.DbContextScope.Interfaces.IDbContextFactory
{
    private readonly IConfigProvider _configProvider;

    public DbContextFactory(IConfigProvider configProvider)
    {
        _configProvider = configProvider;
    }

    public TDbContext CreateDbContext<TDbContext>() where TDbContext : DbContext
    {
        var optionsBuilder = new DbContextOptionsBuilder<TDbContext>();
        var options = optionsBuilder.UseSqlServer(_configProvider.ConnectionString);

        return ((TDbContext)Activator.CreateInstance(typeof(TDbContext), options.Options)!);
    }
}
