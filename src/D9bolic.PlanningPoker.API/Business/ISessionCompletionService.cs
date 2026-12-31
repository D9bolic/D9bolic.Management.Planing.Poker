using System.Security.Claims;
using D9bolic.Authorization;
using D9bolic.PlanningPoker.API.Dtos;
using D9bolic.PlanningPoker.API.Entities;
using D9bolic.PlanningPoker.API.Hub;
using D9bolic.PlanningPoker.API.Hub.Dtos;
using Microsoft.AspNetCore.SignalR;

namespace D9bolic.PlanningPoker.API.Business;

/// <summary>
/// Persists the outcome of a planning-poker session held on the voting hub and notifies
/// <see cref="EstimationCompletedHub"/> subscribers (Scope.API).
/// </summary>
public interface ISessionCompletionService
{
    /// <summary>
    /// Saves the per-role estimates for <paramref name="ticketId"/> derived from the request
    /// (majority vote per role, overridden by admin-chosen final values), writes the legacy
    /// <c>Ticket.Estimation</c> marker and broadcasts <c>EstimationCompleted</c>.
    /// Idempotent per ticket: a repeated call replaces the ticket's estimation rows.
    /// </summary>
    /// <param name="ticketId">Local PP ticket id.</param>
    /// <param name="request">Votes and optional final values.</param>
    /// <param name="caller">
    /// The authenticated caller. Admins may complete any ticket; everyone else (Leads) only tickets whose
    /// <see cref="Ticket.OwnerSubjectId"/> equals their <c>sub</c> claim.
    /// </param>
    /// <param name="cancellationToken">Cancellation token for the broadcast.</param>
    /// <returns>The persisted per-role estimates.</returns>
    /// <exception cref="KeyNotFoundException">The ticket does not exist.</exception>
    /// <exception cref="ArgumentException">The request carries no usable vote or final value, or an unknown estimation type.</exception>
    /// <exception cref="UnauthorizedAccessException">The caller is not an Admin and does not own the ticket.</exception>
    Task<CompletedSessionDto> Complete(
        int ticketId,
        CompleteSessionRequest request,
        ClaimsPrincipal caller,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Default <see cref="ISessionCompletionService"/>: the persistence half of the former
/// <c>EstimationHub.SaveEstimate</c>, now driven over REST by the head UI.
/// </summary>
public sealed class SessionCompletionService : ISessionCompletionService
{
    /// <summary>SignalR event name published on <see cref="EstimationCompletedHub"/>.</summary>
    public const string EstimationCompletedEvent = "EstimationCompleted";

    private readonly ITicketService _ticketService;
    private readonly ITicketEstimationService _estimationService;
    private readonly ITShirtSizeService _tShirtSizeService;
    private readonly IHubContext<EstimationCompletedHub> _completedHubContext;
    private readonly ILogger<SessionCompletionService> _logger;

    /// <summary>Creates the service.</summary>
    public SessionCompletionService(
        ITicketService ticketService,
        ITicketEstimationService estimationService,
        ITShirtSizeService tShirtSizeService,
        IHubContext<EstimationCompletedHub> completedHubContext,
        ILogger<SessionCompletionService> logger)
    {
        _ticketService = ticketService;
        _estimationService = estimationService;
        _tShirtSizeService = tShirtSizeService;
        _completedHubContext = completedHubContext;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<CompletedSessionDto> Complete(
        int ticketId,
        CompleteSessionRequest request,
        ClaimsPrincipal caller,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(caller);

        if (!Enum.IsDefined(request.EstimationType))
            throw new ArgumentException($"Unknown estimation type {(int)request.EstimationType}.", nameof(request));

        var estimationType = request.EstimationType;

        var votesByRole = (request.Votes ?? Array.Empty<CompleteSessionVote>())
            .Where(vote => vote is not null && IsRealVote(vote.Value))
            .Select(vote => (Parsed: TryParseRole(vote.Role, out var role), Role: role, vote.Value))
            .Where(vote => vote.Parsed)
            .GroupBy(vote => vote.Role)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<string>)group.Select(vote => vote.Value).ToList());

        var finalValueByRole = new Dictionary<TeamRole, string>();
        foreach (var finalValue in request.FinalValues ?? Array.Empty<CompleteSessionRoleValue>())
        {
            if (finalValue is not null && IsRealVote(finalValue.Value) && TryParseRole(finalValue.Role, out var role))
                finalValueByRole[role] = finalValue.Value;
        }

        var roles = votesByRole.Keys.Union(finalValueByRole.Keys).OrderBy(role => role).ToList();
        if (roles.Count == 0)
            throw new ArgumentException("The request carries no votes or final values to save.", nameof(request));

        var ticket = (await _ticketService.GetAll()).FirstOrDefault(t => t.Id == ticketId)
                     ?? throw new KeyNotFoundException($"Ticket {ticketId} not found.");

        OwnershipGuard.EnsureOwnerOrAdmin(caller, ticket.OwnerSubjectId);

        var tShirtSizes = estimationType == EstimationType.TShirt
            ? (await _tShirtSizeService.GetAll()).ToList()
            : new List<TShirtSize>();

        var estimationRows = roles
            .Select(role => BuildEstimationRow(
                ticketId,
                role,
                estimationType,
                votesByRole.GetValueOrDefault(role, Array.Empty<string>()),
                finalValueByRole.GetValueOrDefault(role),
                tShirtSizes))
            .ToList();

        if (ticket.EstimationType != estimationType)
        {
            ticket.EstimationType = estimationType;
            await _ticketService.Update(ticket);
        }

        await _estimationService.SaveEstimations(ticketId, estimationRows);

        var legacyMarkerRow = estimationRows.FirstOrDefault(row => row.Role == TeamRole.Dev)
                              ?? estimationRows.FirstOrDefault();
        if (legacyMarkerRow?.Value is not null)
            await _ticketService.SaveEstimation(ticketId, legacyMarkerRow.Value);

        var completedPayload = BuildEstimationCompletedPayload(
            ticket.JiraTicketKey.Length > 0 ? ticket.JiraTicketKey : ticket.JiraTicketId,
            roles,
            estimationType,
            votesByRole,
            finalValueByRole,
            tShirtSizes);

        try
        {
            await _completedHubContext.Clients.All
                .SendAsync(EstimationCompletedEvent, completedPayload, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex,
                "EstimationCompleted broadcast failed for ticket {TicketId}; Scope falls back to its pull job",
                ticketId);
        }

        return new CompletedSessionDto
        {
            TicketId = ticketId,
            EstimationType = estimationType,
            Roles = estimationRows
                .Select(row => new CompletedRoleEstimateDto
                {
                    Role = row.Role!.Value.ToString(),
                    EstimationType = row.EstimationType,
                    Value = row.Value,
                    MinPoints = row.MinPoints,
                    MaxPoints = row.MaxPoints,
                })
                .ToList(),
        };
    }

    /// <summary>
    /// Returns the mode of <paramref name="votes"/>, breaking ties by the lowest Fibonacci
    /// number (numeric sort) or alphabetically for T-shirt sizes.
    /// </summary>
    internal static string PickMode(IEnumerable<string> votes, EstimationType estimationType)
    {
        var ranked = votes
            .GroupBy(vote => vote)
            .OrderByDescending(group => group.Count())
            .ThenBy(group => estimationType == EstimationType.Fibonacci
                ? (int.TryParse(group.Key, out var number) ? number : int.MaxValue)
                : 0)
            .ThenBy(group => group.Key, StringComparer.Ordinal)
            .First();

        return ranked.Key;
    }

    /// <summary>
    /// Parses a role given as a <see cref="TeamRole"/> member name (case-insensitive) or its numeric value.
    /// </summary>
    internal static bool TryParseRole(string roleText, out TeamRole role)
    {
        role = default;
        return !string.IsNullOrWhiteSpace(roleText)
               && Enum.TryParse(roleText.Trim(), ignoreCase: true, out role)
               && Enum.IsDefined(role);
    }

    private static bool IsRealVote(string value) => !string.IsNullOrWhiteSpace(value) && value != "0";

    private static TicketEstimation BuildEstimationRow(
        int ticketId,
        TeamRole role,
        EstimationType estimationType,
        IReadOnlyList<string> roleVotes,
        string finalValue,
        IReadOnlyList<TShirtSize> tShirtSizes)
    {
        var value = finalValue ?? PickMode(roleVotes, estimationType);

        int? minPoints = null;
        int? maxPoints = null;
        if (estimationType == EstimationType.TShirt)
        {
            var sizeRow = tShirtSizes.FirstOrDefault(size => size.Name == value);
            if (sizeRow is not null)
            {
                minPoints = sizeRow.MinJiraStoryPoints;
                maxPoints = sizeRow.MaxJiraStoryPoints;
            }
        }

        return new TicketEstimation
        {
            TicketId = ticketId,
            Role = role,
            EstimationType = estimationType,
            Value = value,
            MinPoints = minPoints,
            MaxPoints = maxPoints,
        };
    }

    private static EstimationCompletedPayload BuildEstimationCompletedPayload(
        string jiraTicketId,
        IReadOnlyList<TeamRole> roles,
        EstimationType estimationType,
        IReadOnlyDictionary<TeamRole, IReadOnlyList<string>> votesByRole,
        IReadOnlyDictionary<TeamRole, string> finalValueByRole,
        IReadOnlyList<TShirtSize> tShirtSizes)
    {
        var roleResults = roles
            .Select(role =>
            {
                var roleVotes = votesByRole.GetValueOrDefault(role, Array.Empty<string>());
                var finalValue = finalValueByRole.GetValueOrDefault(role);
                return estimationType == EstimationType.Fibonacci
                    ? BuildFibonacciRoleResult(role, roleVotes, finalValue)
                    : BuildTShirtRoleResult(role, roleVotes, finalValue, tShirtSizes);
            })
            .ToList();

        return new EstimationCompletedPayload(jiraTicketId, roleResults);
    }

    /// <summary>
    /// Fibonacci role result: min/max of the numeric votes and the mean snapped to the nearest
    /// Fibonacci number, unless an admin-chosen final value is given (then that value is used).
    /// </summary>
    private static EstimationCompletedRoleResult BuildFibonacciRoleResult(
        TeamRole role,
        IReadOnlyList<string> roleVotes,
        string finalValue)
    {
        var numericVotes = roleVotes
            .Select(vote => int.TryParse(vote, out var number) ? (int?)number : null)
            .Where(number => number.HasValue)
            .Select(number => number!.Value)
            .ToList();

        if (finalValue is not null)
        {
            int? finalPoints = int.TryParse(finalValue, out var parsedFinal) ? parsedFinal : null;
            return new EstimationCompletedRoleResult(
                role,
                EstimationType.Fibonacci,
                finalValue,
                StoryPoints: finalPoints,
                Min: numericVotes.Count > 0 ? numericVotes.Min() : finalPoints,
                Max: numericVotes.Count > 0 ? numericVotes.Max() : finalPoints);
        }

        if (numericVotes.Count == 0)
        {
            return new EstimationCompletedRoleResult(
                role,
                EstimationType.Fibonacci,
                PickMode(roleVotes, EstimationType.Fibonacci),
                StoryPoints: null,
                Min: null,
                Max: null);
        }

        var roundedStoryPoints = FibonacciHelper.RoundToNearest(numericVotes.Average());
        return new EstimationCompletedRoleResult(
            role,
            EstimationType.Fibonacci,
            roundedStoryPoints.ToString(System.Globalization.CultureInfo.InvariantCulture),
            StoryPoints: roundedStoryPoints,
            Min: numericVotes.Min(),
            Max: numericVotes.Max());
    }

    /// <summary>
    /// T-shirt role result: the mode (or the admin-chosen final value) with story points from the size table.
    /// </summary>
    private static EstimationCompletedRoleResult BuildTShirtRoleResult(
        TeamRole role,
        IReadOnlyList<string> roleVotes,
        string finalValue,
        IReadOnlyList<TShirtSize> tShirtSizes)
    {
        var value = finalValue ?? PickMode(roleVotes, EstimationType.TShirt);
        var sizeRow = tShirtSizes.FirstOrDefault(size => string.Equals(size.Name, value, StringComparison.Ordinal));

        return new EstimationCompletedRoleResult(
            role,
            EstimationType.TShirt,
            value,
            StoryPoints: sizeRow?.JiraStoryPoints,
            Min: sizeRow?.MinJiraStoryPoints,
            Max: sizeRow?.MaxJiraStoryPoints);
    }
}
