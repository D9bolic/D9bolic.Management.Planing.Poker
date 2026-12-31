using System.Data;
using D9bolic.EntityFramework.DbContextScope.Interfaces;
using D9bolic.PlanningPoker.API.DataAccess;
using D9bolic.PlanningPoker.API.Dtos;
using D9bolic.PlanningPoker.API.Entities;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace D9bolic.PlanningPoker.API.Business;

public interface ITicketService
{
    Task<IEnumerable<Ticket>> GetAll();

    Task<IEnumerable<Ticket>> GetUnestimated();

    /// <summary>
    /// Returns unestimated tickets where <c>OwnerSubjectId == subjectId</c>.
    /// Tickets with a null <c>OwnerSubjectId</c> are excluded — they predate
    /// ownership tracking and belong to no specific user's queue.
    /// Ordered by <c>JiraTicketPriority</c>, then <c>Id</c> (same as
    /// <see cref="GetUnestimated"/>).
    /// </summary>
    /// <param name="subjectId">The OpenIddict subject claim of the requesting user.</param>
    Task<IEnumerable<Ticket>> GetUnestimatedForUser(string subjectId);

    /// <summary>
    /// Returns tickets that have at least one non-zero estimation row, joined with
    /// those rows. Consumed by the Scope.API pull job which pushes them to Jira +
    /// Scope DB and then deletes the ticket from PP.
    /// </summary>
    Task<IEnumerable<EstimatedTicketDto>> GetEstimated();

    Task<Ticket?> GetByJiraId(string jiraTicketId);

    Task<int> Create(Ticket entity);

    Task Update(Ticket entity);

    Task Delete(int entityId);

    /// <summary>
    /// Persists the agreed final estimate for a ticket after reveal/consensus.
    /// </summary>
    Task SaveEstimation(int ticketId, string value);
}

public class TicketService : ITicketService
{
    private readonly IDbContextScopeFactory _dbContextScopeFactory;

    public TicketService(IDbContextScopeFactory dbContextScopeFactory)
    {
        _dbContextScopeFactory = dbContextScopeFactory;
    }

    public async Task<IEnumerable<Ticket>> GetAll()
    {
        using var scope = _dbContextScopeFactory.CreateReadOnly();
        var context = scope.DbContexts.Get<PlanningPokerDbContext>();
        return await context.Tickets
            .AsNoTracking()
            .OrderBy(t => t.JiraTicketPriority)
            .ThenBy(t => t.Id)
            .ToArrayAsync();
    }

    public async Task<IEnumerable<Ticket>> GetUnestimated()
    {
        using var scope = _dbContextScopeFactory.CreateReadOnly();
        var context = scope.DbContexts.Get<PlanningPokerDbContext>();
        return await context.Tickets
            .AsNoTracking()
            .Where(t => t.Estimation == null)
            .OrderBy(t => t.JiraTicketPriority)
            .ThenBy(t => t.Id)
            .ToArrayAsync();
    }

    public async Task<IEnumerable<Ticket>> GetUnestimatedForUser(string subjectId)
    {
        using var scope = _dbContextScopeFactory.CreateReadOnly();
        var context = scope.DbContexts.Get<PlanningPokerDbContext>();
        return await context.Tickets
            .AsNoTracking()
            // Null-owner tickets are excluded — they predate ownership tracking.
            .Where(t => t.Estimation == null && t.OwnerSubjectId == subjectId)
            .OrderBy(t => t.JiraTicketPriority)
            .ThenBy(t => t.Id)
            .ToArrayAsync();
    }

    public async Task<IEnumerable<EstimatedTicketDto>> GetEstimated()
    {
        using var scope = _dbContextScopeFactory.CreateReadOnly();
        var context = scope.DbContexts.Get<PlanningPokerDbContext>();

        // A ticket is "estimated" if it has at least one non-zero, non-empty estimation row.
        var rows = await (
                from t in context.Tickets.AsNoTracking()
                join e in context.TicketEstimations.AsNoTracking() on t.Id equals e.TicketId
                where e.Value != null && e.Value != "" && e.Value != "0"
                select new { Ticket = t, Estimation = e })
            .ToArrayAsync();

        return rows
            .GroupBy(x => x.Ticket.Id)
            .Select(g =>
            {
                var t = g.First().Ticket;
                return new EstimatedTicketDto
                {
                    Id = t.Id,
                    JiraTicketId = t.JiraTicketId,
                    JiraTicketKey = t.JiraTicketKey,
                    JiraTicketName = t.JiraTicketName,
                    EstimationType = t.EstimationType,
                    Estimations = g.Select(x => new EstimatedTicketRoleDto
                    {
                        Role = x.Estimation.Role,
                        EstimationType = x.Estimation.EstimationType,
                        Value = x.Estimation.Value,
                        MinPoints = x.Estimation.MinPoints,
                        MaxPoints = x.Estimation.MaxPoints,
                    }).ToList(),
                };
            })
            .ToList();
    }

    public async Task<Ticket?> GetByJiraId(string jiraTicketId)
    {
        using var scope = _dbContextScopeFactory.CreateReadOnly();
        var context = scope.DbContexts.Get<PlanningPokerDbContext>();
        return await context.Tickets
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.JiraTicketId == jiraTicketId);
    }

    public async Task<int> Create(Ticket entity)
    {
        using var scope = _dbContextScopeFactory.CreateWithTransaction(IsolationLevel.RepeatableRead);
        var context = scope.DbContexts.Get<PlanningPokerDbContext>();

        // Idempotent: if a ticket with the same JiraTicketId already exists, update its
        // mutable fields (priority, summary, type) and return the existing Id.
        // This prevents duplicate rows when Scope pushes the same ticket multiple times.
        if (!string.IsNullOrWhiteSpace(entity.JiraTicketId))
        {
            var existing = await context.Tickets
                .FirstOrDefaultAsync(t => t.JiraTicketId == entity.JiraTicketId);

            if (existing is not null)
            {
                existing.JiraTicketKey      = entity.JiraTicketKey;
                existing.JiraTicketName     = entity.JiraTicketName;
                existing.JiraTicketPriority = entity.JiraTicketPriority;
                existing.EstimationType     = entity.EstimationType;
                existing.OwnerSubjectId     = entity.OwnerSubjectId;
                // Do not overwrite Estimation — that belongs to the estimation flow.
                await scope.SaveChangesAsync();
                return existing.Id;
            }
        }

        context.Tickets.Add(entity);
        try
        {
            await scope.SaveChangesAsync();
            return entity.Id;
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            // Race: another writer inserted the same JiraTicketId between our read and write.
            // Re-read and return the winner's Id.
            context.Entry(entity).State = EntityState.Detached;
            var winner = await context.Tickets
                .FirstOrDefaultAsync(t => t.JiraTicketId == entity.JiraTicketId);
            if (winner is null) throw;
            return winner.Id;
        }
    }

    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is SqlException sql
        && (sql.Number == 2601 || sql.Number == 2627);

    public async Task Update(Ticket entity)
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
        var ticket = await context.Tickets.FindAsync(entityId)
            ?? throw new KeyNotFoundException($"Ticket {entityId} not found.");
        context.Tickets.Remove(ticket);
        await scope.SaveChangesAsync();
    }

    public async Task SaveEstimation(int ticketId, string value)
    {
        using var scope = _dbContextScopeFactory.CreateWithTransaction(IsolationLevel.ReadCommitted);
        var context = scope.DbContexts.Get<PlanningPokerDbContext>();
        var ticket = await context.Tickets.FindAsync(ticketId)
            ?? throw new KeyNotFoundException($"Ticket {ticketId} not found.");
        ticket.Estimation = value;
        await scope.SaveChangesAsync();
    }
}
