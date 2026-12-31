using D9bolic.PlanningPoker.API.Client;
using D9bolic.PlanningPoker.UI.Blazor.Client.Components.Dialogs;
using D9bolic.UI.Blazor.Controls.Dialogs;
using MudBlazor;

namespace D9bolic.PlanningPoker.UI.Blazor.Client.Services;

public interface ITicketService
{
    /// <summary>
    /// Returns all tickets (admin global view — <c>GET /Tickets</c>).
    /// Callers with only the Lead role MUST use <see cref="GetMyTickets"/> instead.
    /// </summary>
    Task<IEnumerable<Ticket>> GetTickets();

    /// <summary>
    /// Returns unestimated tickets owned by the currently authenticated user
    /// (<c>GET /Tickets/Unestimated/Mine</c>).  This is the per-user queue used by
    /// the Lead role so they never see another owner's tickets.
    /// </summary>
    Task<IEnumerable<Ticket>> GetMyTickets();

    /// <summary>
    /// Opens <see cref="TicketDialog"/> to collect input, then POSTs the new ticket via the API.
    /// Returns the created <see cref="Ticket"/> with its assigned Id, or <c>null</c> if cancelled.
    /// </summary>
    Task<Ticket?> CreateTicket();

    /// <summary>
    /// Opens <see cref="TicketDialog"/> pre-populated with <paramref name="ticket"/>, then PUTs the
    /// updated ticket via the API.
    /// </summary>
    Task UpdateTicket(Ticket ticket);

    /// <summary>
    /// Opens a <see cref="ConfirmationDialog"/> and, on confirmation, DELETEs the ticket via the API.
    /// Returns <c>true</c> if the ticket was deleted, <c>false</c> if the user cancelled.
    /// </summary>
    Task<bool> TryDeleteTicket(Ticket ticket);
}

public class TicketService : ITicketService
{
    private readonly ID9bolicPlanningPokerAPIClient _apiClient;
    private readonly IDialogService _dialogService;
    private readonly ISnackbar _snackbar;

    public TicketService(
        ID9bolicPlanningPokerAPIClient apiClient,
        IDialogService dialogService,
        ISnackbar snackbar)
    {
        _apiClient = apiClient;
        _dialogService = dialogService;
        _snackbar = snackbar;
    }

    public async Task<IEnumerable<Ticket>> GetTickets()
    {
        var tickets = await _apiClient.TicketResource.GetTickets(CancellationToken.None);
        return tickets
            .OrderBy(t => StripLexorankBucket(t.JiraTicketPriority), StringComparer.Ordinal)
            .ThenBy(t => t.Id);
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<Ticket>> GetMyTickets()
    {
        // GET /Tickets/Unestimated/Mine — scoped to the caller's own sub claim.
        // The server excludes tickets with no owner and tickets owned by other users,
        // so a Lead can never accidentally see another owner's work through this path.
        var tickets = await _apiClient.TicketResource.GetMyUnestimated(CancellationToken.None);
        return tickets
            .OrderBy(t => StripLexorankBucket(t.JiraTicketPriority), StringComparer.Ordinal)
            .ThenBy(t => t.Id);
    }

    // Jira lexorank format: "<bucket>|<rank>" (e.g. "0|i00007:"). The bucket prefix
    // is a rebalance generation marker — Jira's backlog ignores it and orders solely
    // by the part after '|'. Without stripping, all "0|..." ranks sort before "1|...".
    private static string StripLexorankBucket(string? priority)
    {
        if (string.IsNullOrEmpty(priority)) return string.Empty;
        var pipe = priority.IndexOf('|');
        return pipe < 0 ? priority : priority[(pipe + 1)..];
    }

    public async Task<Ticket?> CreateTicket()
    {
        var model = new Ticket();

        var parameters = new DialogParameters
        {
            { "Title", "Add new ticket" },
            { "Icon", Icons.Material.Filled.Add },
            { "Model", model }
        };

        var options = new DialogOptions { CloseButton = true, MaxWidth = MaxWidth.Medium };
        var dialog = await _dialogService.ShowAsync<TicketDialog>("Add new ticket", parameters, options);
        var dialogResult = await dialog.Result;
        if (dialogResult.Canceled)
            return null;

        var result = dialogResult.Data as Ticket;
        var id = await _apiClient.TicketResource.CreateTicket(
            new TicketResource.CreateTicketParams { Body = result },
            CancellationToken.None);
        result!.Id = id;

        _snackbar.Add($"Ticket {result.JiraTicketId} created", Severity.Success);
        return result;
    }

    public async Task UpdateTicket(Ticket ticket)
    {
        var parameters = new DialogParameters
        {
            { "Title", $"Edit {ticket.JiraTicketId}" },
            { "Icon", Icons.Material.Filled.Edit },
            { "Model", ticket }
        };

        var options = new DialogOptions { CloseButton = true, MaxWidth = MaxWidth.Medium };
        var dialog = await _dialogService.ShowAsync<TicketDialog>($"Edit {ticket.JiraTicketId}", parameters, options);
        var dialogResult = await dialog.Result;
        if (dialogResult.Canceled)
            return;

        var result = dialogResult.Data as Ticket;
        await _apiClient.TicketResource.UpdateTicket(
            new TicketResource.UpdateTicketParams { Body = result },
            CancellationToken.None);

        _snackbar.Add($"Ticket {result!.JiraTicketId} updated", Severity.Success);
    }

    public async Task<bool> TryDeleteTicket(Ticket ticket)
    {
        var parameters = new DialogParameters
        {
            { "Title", $"Delete {ticket.JiraTicketId}" },
            { "Icon", Icons.Material.Filled.Delete },
            { "Message", $"Do you really want to delete ticket {ticket.JiraTicketId} — {ticket.JiraTicketName}?" }
        };

        var options = new DialogOptions { CloseButton = true, MaxWidth = MaxWidth.Medium };
        var dialog = await _dialogService.ShowAsync<ConfirmationDialog>($"Delete {ticket.JiraTicketId}", parameters, options);
        var result = await dialog.Result;
        if (result.Canceled)
            return false;

        await _apiClient.TicketResource.DeleteTicket(ticket.Id, CancellationToken.None);
        _snackbar.Add($"Ticket {ticket.JiraTicketId} deleted", Severity.Success);
        return true;
    }
}
