using D9bolic.PlanningPoker.API.Client;
using D9bolic.PlanningPoker.UI.Blazor.Client.Models.Session;
using ContractsEstimationType = D9bolic.PlanningPoker.Voting.Contracts.EstimationType;
using SessionOutcomeDto = D9bolic.PlanningPoker.Voting.Contracts.SessionOutcomeDto;
using SessionTicketDto = D9bolic.PlanningPoker.Voting.Contracts.SessionTicketDto;
using TShirtSizeDto = D9bolic.PlanningPoker.Voting.Contracts.TShirtSizeDto;

namespace D9bolic.PlanningPoker.UI.Blazor.Client.Services;

/// <summary>
/// Runner-side (Admin/Lead) orchestration of a voting session between the local PlanningPoker
/// REST API and the voting hub on the VM. Voters never use this service, so the voter path
/// makes no REST calls.
/// </summary>
public interface IEstimationSessionCoordinator
{
    /// <summary>
    /// Raised after a session was saved, so ticket lists can reload their local queue.
    /// </summary>
    event Func<Task>? QueueChanged;

    /// <summary>
    /// Builds a <see cref="SessionTicketDto"/> from <paramref name="ticket"/> and the T-shirt sizes
    /// read from the local REST API, then opens the session on the voting hub.
    /// </summary>
    Task<SessionTicketDto> OpenSessionAsync(Ticket ticket);

    /// <summary>
    /// Saves the session: reads the votes from the hub, posts them to
    /// <c>/Estimations/Sessions/{ticketId}/Complete</c>, and ends the hub session with the persisted
    /// per-role values (or, when the API returns none, the values derived locally by
    /// <see cref="SessionOutcomeCalculator"/>).
    /// Throws when any step fails; the hub session then stays open (or is ended on the next
    /// retry, since the completion endpoint is idempotent), so the caller can retry.
    /// </summary>
    Task<SessionOutcomeDto> SaveSessionAsync(int ticketId, IReadOnlyList<TShirtSizeDto> tShirtSizes);

    /// <summary>
    /// Opens the next unestimated ticket of the caller's queue other than
    /// <paramref name="completedTicketId"/>. Returns <c>null</c> when the queue is empty.
    /// </summary>
    Task<SessionTicketDto?> OpenNextPendingAsync(int completedTicketId);

    /// <summary>
    /// Best-effort persistence of a changed estimation type to the local ticket row, so a reopened
    /// session starts with the same scale. Returns <c>false</c> when the ticket is unknown or the
    /// update failed.
    /// </summary>
    Task<bool> PersistEstimationTypeAsync(int ticketId, ContractsEstimationType estimationType);
}

/// <summary>
/// Default <see cref="IEstimationSessionCoordinator"/>: PlanningPoker API client for ticket data,
/// <see cref="ISessionCompletionClient"/> for the save, and <see cref="IPlanningPokerHubService"/>
/// for the voting hub.
/// </summary>
public sealed class EstimationSessionCoordinator : IEstimationSessionCoordinator
{
    private const string JiraBrowseBaseUrl = "https://jira.example.com/browse/";

    private readonly IPlanningPokerHubService _hub;
    private readonly ITicketService _ticketService;
    private readonly ITShirtSizeService _tShirtSizeService;
    private readonly ISessionCompletionClient _completionClient;
    private readonly ID9bolicPlanningPokerAPIClient _apiClient;
    private readonly Dictionary<int, Ticket> _openedTickets = new();

    /// <summary>Creates the coordinator.</summary>
    public EstimationSessionCoordinator(
        IPlanningPokerHubService hub,
        ITicketService ticketService,
        ITShirtSizeService tShirtSizeService,
        ISessionCompletionClient completionClient,
        ID9bolicPlanningPokerAPIClient apiClient)
    {
        _hub = hub;
        _ticketService = ticketService;
        _tShirtSizeService = tShirtSizeService;
        _completionClient = completionClient;
        _apiClient = apiClient;
    }

    /// <inheritdoc />
    public event Func<Task>? QueueChanged;

    /// <inheritdoc />
    public async Task<SessionTicketDto> OpenSessionAsync(Ticket ticket)
    {
        var tShirtSizes = await _tShirtSizeService.GetTShirtSizes();
        var sessionTicket = ToSessionTicket(ticket, tShirtSizes);

        await _hub.ConnectAsync();
        await _hub.OpenSessionAsync(sessionTicket);

        _openedTickets[ticket.Id] = ticket;
        return sessionTicket;
    }

    /// <inheritdoc />
    public async Task<SessionOutcomeDto> SaveSessionAsync(int ticketId, IReadOnlyList<TShirtSizeDto> tShirtSizes)
    {
        var sessionResult = await _hub.GetSessionResultAsync(ticketId);
        if (sessionResult.Votes.Count == 0)
            throw new InvalidOperationException("No votes were cast in this session; nothing to save.");

        var request = SessionCompletionRequest.FromSessionResult(sessionResult);
        var savedOutcome = await _completionClient.CompleteAsync(ticketId, request)
                           ?? SessionOutcomeCalculator.Calculate(sessionResult, tShirtSizes);

        try
        {
            await _hub.EndSessionAsync(ticketId, savedOutcome);
        }
        catch (Exception endSessionError)
        {
            throw new InvalidOperationException(
                $"The estimate was saved, but the voting session could not be closed ({endSessionError.Message}). Press Save again to close it.",
                endSessionError);
        }

        _openedTickets.Remove(ticketId);

        if (QueueChanged is { } queueChangedHandler)
            await queueChangedHandler();

        return savedOutcome;
    }

    /// <inheritdoc />
    public async Task<SessionTicketDto?> OpenNextPendingAsync(int completedTicketId)
    {
        var myTickets = await _ticketService.GetMyTickets();
        var nextTicket = myTickets.FirstOrDefault(ticket =>
            ticket.Id != completedTicketId && string.IsNullOrEmpty(ticket.Estimation));

        return nextTicket is null ? null : await OpenSessionAsync(nextTicket);
    }

    /// <inheritdoc />
    public async Task<bool> PersistEstimationTypeAsync(int ticketId, ContractsEstimationType estimationType)
    {
        if (!_openedTickets.TryGetValue(ticketId, out var ticket))
            return false;

        try
        {
            ticket.EstimationType = (EstimationType)(int)estimationType;
            await _apiClient.TicketResource.UpdateTicket(
                new TicketResource.UpdateTicketParams { Body = ticket },
                CancellationToken.None);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static SessionTicketDto ToSessionTicket(Ticket ticket, IEnumerable<TShirtSize> tShirtSizes)
    {
        var jiraKey = string.IsNullOrWhiteSpace(ticket.JiraTicketKey) ? ticket.JiraTicketId : ticket.JiraTicketKey;

        return new SessionTicketDto
        {
            TicketId = ticket.Id,
            Key = jiraKey ?? string.Empty,
            Title = ticket.JiraTicketName ?? string.Empty,
            Url = string.IsNullOrWhiteSpace(jiraKey) ? null : JiraBrowseBaseUrl + jiraKey,
            EstimationType = (ContractsEstimationType)(int)ticket.EstimationType,
            TShirtSizes = tShirtSizes
                .Select(size => new TShirtSizeDto
                {
                    Name = size.Name ?? string.Empty,
                    DisplayName = size.DisplayName,
                    JiraStoryPoints = size.JiraStoryPoints,
                    MinJiraStoryPoints = size.MinJiraStoryPoints,
                    MaxJiraStoryPoints = size.MaxJiraStoryPoints,
                })
                .ToList(),
        };
    }
}
