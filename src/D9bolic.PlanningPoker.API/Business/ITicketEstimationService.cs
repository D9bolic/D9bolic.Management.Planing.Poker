using System.Data;
using D9bolic.EntityFramework.DbContextScope.Interfaces;
using D9bolic.PlanningPoker.API.DataAccess;
using D9bolic.PlanningPoker.API.Entities;
using Microsoft.EntityFrameworkCore;

namespace D9bolic.PlanningPoker.API.Business;

/// <summary>
/// Manages the per-role estimation rows for a ticket.
/// The legacy <c>Ticket.Estimation</c> column is NOT touched here — it remains as a
/// soft-deprecated "at-some-point estimated" marker written by <see cref="ITicketService.SaveEstimation"/>.
/// </summary>
public interface ITicketEstimationService
{
    /// <summary>Returns all estimation rows for the given ticket.</summary>
    Task<IEnumerable<TicketEstimation>> GetByTicket(int ticketId);

    /// <summary>Returns a single estimation row by primary key.</summary>
    Task<TicketEstimation?> Get(int id);

    /// <summary>Inserts a new estimation row and returns its generated Id.</summary>
    Task<int> Create(TicketEstimation estimation);

    /// <summary>
    /// Atomically replaces all estimation rows for the ticket with the provided set.
    /// Rows where <c>Value</c> is null, empty, or "0" are skipped — zero is treated as
    /// "no vote" per architect spec.
    /// </summary>
    Task SaveEstimations(int ticketId, IEnumerable<TicketEstimation> estimations);

    /// <summary>
    /// Upserts a Role=null marker row to indicate the ticket already has a Jira estimate.
    /// Idempotent: replaces any existing Role=null row rather than appending a duplicate.
    /// Called by the Scope job after it reads an estimation from Jira.
    /// </summary>
    Task UpsertJiraEstimated(int ticketId, string value);

    /// <summary>Deletes all estimation rows for the ticket. Used by the Scope job.</summary>
    Task DeleteByTicket(int ticketId);
}

public class TicketEstimationService : ITicketEstimationService
{
    private readonly IDbContextScopeFactory _dbContextScopeFactory;

    public TicketEstimationService(IDbContextScopeFactory dbContextScopeFactory)
    {
        _dbContextScopeFactory = dbContextScopeFactory;
    }

    public async Task<IEnumerable<TicketEstimation>> GetByTicket(int ticketId)
    {
        using var scope = _dbContextScopeFactory.CreateReadOnly();
        var context = scope.DbContexts.Get<PlanningPokerDbContext>();
        return await context.TicketEstimations
            .AsNoTracking()
            .Where(e => e.TicketId == ticketId)
            .ToArrayAsync();
    }

    public async Task<TicketEstimation?> Get(int id)
    {
        using var scope = _dbContextScopeFactory.CreateReadOnly();
        var context = scope.DbContexts.Get<PlanningPokerDbContext>();
        return await context.TicketEstimations
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == id);
    }

    public async Task<int> Create(TicketEstimation estimation)
    {
        using var scope = _dbContextScopeFactory.CreateWithTransaction(IsolationLevel.ReadCommitted);
        var context = scope.DbContexts.Get<PlanningPokerDbContext>();
        context.TicketEstimations.Add(estimation);
        await scope.SaveChangesAsync();
        return estimation.Id;
    }

    public async Task SaveEstimations(int ticketId, IEnumerable<TicketEstimation> estimations)
    {
        // Filter out zero/empty votes before touching the DB (architect "zero == no vote" rule).
        var validRows = estimations
            .Where(e => !string.IsNullOrWhiteSpace(e.Value) && e.Value != "0")
            .ToList();

        using var scope = _dbContextScopeFactory.CreateWithTransaction(IsolationLevel.ReadCommitted);
        var context = scope.DbContexts.Get<PlanningPokerDbContext>();

        // Delete all existing rows for this ticket in the same transaction.
        var existing = await context.TicketEstimations
            .Where(e => e.TicketId == ticketId)
            .ToListAsync();
        context.TicketEstimations.RemoveRange(existing);

        // Insert the new set (only valid rows survive the filter above).
        foreach (var row in validRows)
        {
            row.TicketId = ticketId;
            context.TicketEstimations.Add(row);
        }

        await scope.SaveChangesAsync();
    }

    public async Task UpsertJiraEstimated(int ticketId, string value)
    {
        using var scope = _dbContextScopeFactory.CreateWithTransaction(IsolationLevel.ReadCommitted);
        var context = scope.DbContexts.Get<PlanningPokerDbContext>();

        // Replace the existing Role=null row, or insert one if absent.
        var existing = await context.TicketEstimations
            .FirstOrDefaultAsync(e => e.TicketId == ticketId && e.Role == null);

        if (existing is not null)
        {
            existing.Value = value;
        }
        else
        {
            // Derive EstimationType from the parent ticket so the row is self-consistent.
            var ticket = await context.Tickets.FindAsync(ticketId)
                ?? throw new KeyNotFoundException($"Ticket {ticketId} not found.");

            context.TicketEstimations.Add(new TicketEstimation
            {
                TicketId = ticketId,
                Role = null,
                EstimationType = ticket.EstimationType,
                Value = value,
            });
        }

        await scope.SaveChangesAsync();
    }

    public async Task DeleteByTicket(int ticketId)
    {
        using var scope = _dbContextScopeFactory.CreateWithTransaction(IsolationLevel.ReadCommitted);
        var context = scope.DbContexts.Get<PlanningPokerDbContext>();

        var rows = await context.TicketEstimations
            .Where(e => e.TicketId == ticketId)
            .ToListAsync();

        context.TicketEstimations.RemoveRange(rows);
        await scope.SaveChangesAsync();
    }
}
