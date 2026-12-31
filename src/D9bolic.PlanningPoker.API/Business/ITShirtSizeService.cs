using System.Data;
using D9bolic.EntityFramework.DbContextScope.Interfaces;
using D9bolic.PlanningPoker.API.DataAccess;
using D9bolic.PlanningPoker.API.Entities;
using Microsoft.EntityFrameworkCore;

namespace D9bolic.PlanningPoker.API.Business;

public interface ITShirtSizeService
{
    Task<IEnumerable<TShirtSize>> GetAll();

    Task<TShirtSize?> GetById(int id);

    Task<int> Create(TShirtSize entity);

    Task Update(TShirtSize entity);

    Task Delete(int entityId);
}

public class TShirtSizeService : ITShirtSizeService
{
    private readonly IDbContextScopeFactory _dbContextScopeFactory;

    public TShirtSizeService(IDbContextScopeFactory dbContextScopeFactory)
    {
        _dbContextScopeFactory = dbContextScopeFactory;
    }

    public async Task<IEnumerable<TShirtSize>> GetAll()
    {
        using var scope = _dbContextScopeFactory.CreateReadOnly();
        var context = scope.DbContexts.Get<PlanningPokerDbContext>();
        return await context.TShirtSizes.AsNoTracking().ToArrayAsync();
    }

    public async Task<TShirtSize?> GetById(int id)
    {
        using var scope = _dbContextScopeFactory.CreateReadOnly();
        var context = scope.DbContexts.Get<PlanningPokerDbContext>();
        return await context.TShirtSizes.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id);
    }

    public async Task<int> Create(TShirtSize entity)
    {
        using var scope = _dbContextScopeFactory.CreateWithTransaction(IsolationLevel.ReadCommitted);
        var context = scope.DbContexts.Get<PlanningPokerDbContext>();
        context.TShirtSizes.Add(entity);
        await scope.SaveChangesAsync();
        return entity.Id;
    }

    public async Task Update(TShirtSize entity)
    {
        using var scope = _dbContextScopeFactory.CreateWithTransaction(IsolationLevel.ReadCommitted);
        var context = scope.DbContexts.Get<PlanningPokerDbContext>();
        context.Entry(entity).State = EntityState.Modified;
        await scope.SaveChangesAsync();
    }

    public async Task Delete(int entityId)
    {
        using var scope = _dbContextScopeFactory.CreateWithTransaction(IsolationLevel.ReadCommitted);
        var context = scope.DbContexts.Get<PlanningPokerDbContext>();
        var size = await context.TShirtSizes.FindAsync(entityId)
            ?? throw new KeyNotFoundException($"TShirtSize {entityId} not found.");
        context.TShirtSizes.Remove(size);
        await scope.SaveChangesAsync();
    }
}
