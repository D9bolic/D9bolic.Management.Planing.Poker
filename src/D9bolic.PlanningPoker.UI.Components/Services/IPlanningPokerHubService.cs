using D9bolic.PlanningPoker.Voting.Contracts;
using Microsoft.AspNetCore.SignalR.Client;

namespace D9bolic.PlanningPoker.UI.Blazor.Client.Services;

/// <summary>
/// Abstraction over the SignalR connection to the voting hub on the voter site
/// (<c>{API:URL:PlanningPokerHub}/hubs/estimation</c>).
///
/// Consumers inject this interface, subscribe to events, and call hub methods.
/// The concrete implementation manages the <see cref="HubConnection"/> lifecycle,
/// automatic reconnect, and access-token refresh so that components stay focused on
/// session UI state. Method and event names come from <see cref="VotingHubMethods"/>
/// and <see cref="VotingHubEvents"/>.
/// </summary>
public interface IPlanningPokerHubService : IAsyncDisposable
{
    /// <summary>Establishes the SignalR connection and joins the lobby (idempotent after first call).</summary>
    Task ConnectAsync(CancellationToken ct = default);

    /// <summary>Joins the lobby group and returns the sessions currently open on the hub.</summary>
    Task<IReadOnlyList<SessionTicketDto>> JoinLobbyAsync();

    /// <summary>
    /// Admin/Lead: opens (or refreshes the ticket info of) the in-memory session for
    /// <paramref name="ticket"/>; the hub broadcasts <see cref="OnTicketSelected"/> to the lobby.
    /// </summary>
    Task OpenSessionAsync(SessionTicketDto ticket);

    /// <summary>Joins the estimation group for <paramref name="ticketId"/>.</summary>
    Task JoinSessionAsync(int ticketId);

    /// <summary>Submits the caller's vote for <paramref name="ticketId"/>.</summary>
    Task SubmitVoteAsync(int ticketId, string value);

    /// <summary>Admin/Lead: reveals all votes to every participant.</summary>
    Task RequestRevealAsync(int ticketId);

    /// <summary>Admin/Lead: clears all votes and resets the round to <see cref="SessionStatus.Voting"/>.</summary>
    Task RestartVoteAsync(int ticketId);

    /// <summary>
    /// Admin/Lead: changes the estimation scale of the open session (in memory on the hub),
    /// clears all votes, and triggers a fresh <see cref="OnSessionState"/> broadcast.
    /// </summary>
    Task ChangeEstimationTypeAsync(int ticketId, EstimationType estimationType);

    /// <summary>Admin/Lead: non-destructive read of the votes cast in the session.</summary>
    Task<SessionResultDto> GetSessionResultAsync(int ticketId);

    /// <summary>
    /// Admin/Lead: removes the session from the hub and sends <see cref="OnSessionEnded"/>
    /// with <paramref name="outcome"/> to its participants.
    /// </summary>
    Task EndSessionAsync(int ticketId, SessionOutcomeDto outcome);

    /// <summary>Current state of the underlying <see cref="HubConnection"/>.</summary>
    HubConnectionState ConnectionState { get; }

    /// <summary>Sessions open on the hub, as last reported by <c>JoinLobby</c> or <see cref="OnOpenSessions"/>.</summary>
    IReadOnlyList<SessionTicketDto> OpenSessions { get; }

    /// <summary>
    /// Fired when the hub sends a full session snapshot: after <see cref="JoinSessionAsync"/>,
    /// after a restart and after an estimation-type change.
    /// </summary>
    event Func<SessionStateDto, Task>? OnSessionState;

    /// <summary>
    /// Fired when a voter joins or leaves the session.
    /// The <see cref="bool"/> argument is <c>true</c> when the voter disconnected.
    /// </summary>
    event Func<VoterDto, bool, Task>? OnVoterChanged;

    /// <summary>
    /// Fired when any participant submits a vote (value hidden until reveal).
    /// <para>Parameters: <c>(userId, hasVoted)</c></para>
    /// </summary>
    event Func<string, bool, Task>? OnVoteSubmitted;

    /// <summary>Fired for session admins only: a voter's vote including its value.</summary>
    event Func<VoterDto, Task>? OnAdminVoteDetail;

    /// <summary>Fired when the admin reveals all votes, grouped by role with values visible.</summary>
    event Func<IReadOnlyList<RoleVoteDto>, Task>? OnRevealed;

    /// <summary>Fired when the admin ends the session after saving; carries the final per-role values.</summary>
    event Func<int, SessionOutcomeDto, Task>? OnSessionEnded;

    /// <summary>Fired whenever the set of open sessions on the hub changes.</summary>
    event Func<IReadOnlyList<SessionTicketDto>, Task>? OnOpenSessions;

    /// <summary>Fired when an admin opens a session; every lobby member (including the admin) receives it.</summary>
    event Func<SessionTicketDto, Task>? OnTicketSelected;

    /// <summary>
    /// Fired when the hub connection is permanently closed (not reconnecting).
    /// The <see cref="Exception"/> argument is non-null if the closure was due to an error.
    /// </summary>
    event Func<Exception?, Task>? OnConnectionClosed;
}
