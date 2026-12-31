using D9bolic.PlanningPoker.UI.Blazor.Client.Configuration;
using D9bolic.PlanningPoker.Voting.Contracts;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.SignalR.Client;

namespace D9bolic.PlanningPoker.UI.Blazor.Client.Services;

/// <summary>
/// SignalR client for the voting hub hosted by the voter site on the VM.
///
/// Responsibilities:
/// <list type="bullet">
///   <item>Build and manage the <see cref="HubConnection"/> lifecycle against
///   <c>{API:URL:PlanningPokerHub}/hubs/estimation</c> (same origin when the setting is empty).</item>
///   <item>Provide the access token to the SignalR transport via <see cref="IHubAccessTokenProvider"/>.</item>
///   <item>Expose typed C# events that map to each hub server-to-client message.</item>
/// </list>
/// </summary>
public sealed class PlanningPokerHubService : IPlanningPokerHubService
{
    private readonly IHubAccessTokenProvider _tokenProvider;
    private readonly IPlanningPokerApiConfiguration _config;
    private readonly NavigationManager _navigationManager;

    private HubConnection? _connection;
    private Task? _connectTask;
    private int? _lastJoinedTicketId;
    private IReadOnlyList<SessionTicketDto> _openSessions = Array.Empty<SessionTicketDto>();

    /// <summary>Creates the hub client; the connection is only opened by <see cref="ConnectAsync"/>.</summary>
    public PlanningPokerHubService(
        IHubAccessTokenProvider tokenProvider,
        IPlanningPokerApiConfiguration config,
        NavigationManager navigationManager)
    {
        _tokenProvider = tokenProvider;
        _config = config;
        _navigationManager = navigationManager;
    }

    /// <inheritdoc />
    public HubConnectionState ConnectionState =>
        _connection?.State ?? HubConnectionState.Disconnected;

    /// <inheritdoc />
    public IReadOnlyList<SessionTicketDto> OpenSessions => _openSessions;

    /// <inheritdoc />
    public event Func<SessionStateDto, Task>? OnSessionState;

    /// <inheritdoc />
    public event Func<VoterDto, bool, Task>? OnVoterChanged;

    /// <inheritdoc />
    public event Func<string, bool, Task>? OnVoteSubmitted;

    /// <inheritdoc />
    public event Func<VoterDto, Task>? OnAdminVoteDetail;

    /// <inheritdoc />
    public event Func<IReadOnlyList<RoleVoteDto>, Task>? OnRevealed;

    /// <inheritdoc />
    public event Func<int, SessionOutcomeDto, Task>? OnSessionEnded;

    /// <inheritdoc />
    public event Func<IReadOnlyList<SessionTicketDto>, Task>? OnOpenSessions;

    /// <inheritdoc />
    public event Func<SessionTicketDto, Task>? OnTicketSelected;

    /// <inheritdoc />
    public event Func<Exception?, Task>? OnConnectionClosed;

    /// <summary>
    /// Builds and starts the <see cref="HubConnection"/> if it is not already connected, then joins the lobby.
    /// Concurrent callers share the same in-flight connect, so a component that connects while another
    /// one is still starting the connection only continues once it is usable.
    /// </summary>
    public Task ConnectAsync(CancellationToken ct = default)
    {
        if (_connectTask is { IsCompleted: false })
            return _connectTask;

        if (_connection is not null &&
            _connection.State != HubConnectionState.Disconnected)
            return Task.CompletedTask;

        _connectTask = ConnectCoreAsync(ct);
        return _connectTask;
    }

    private async Task ConnectCoreAsync(CancellationToken ct)
    {
        if (_connection is not null)
        {
            await _connection.DisposeAsync();
            _connection = null;
        }

        _connection = new HubConnectionBuilder()
            .WithUrl(BuildHubUri(), options =>
            {
                options.AccessTokenProvider = () => _tokenProvider.GetAccessTokenAsync();

                if (!OperatingSystem.IsBrowser())
                {
                    options.HttpMessageHandlerFactory = _ =>
                        new HttpClientHandler
                        {
                            ServerCertificateCustomValidationCallback =
                                HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
                        };
                }
            })
            .WithAutomaticReconnect(new[]
            {
                TimeSpan.Zero,
                TimeSpan.FromSeconds(2),
                TimeSpan.FromSeconds(5),
                TimeSpan.FromSeconds(10),
                TimeSpan.FromSeconds(30),
            })
            .Build();

        RegisterHandlers(_connection);

        var connection = _connection;
        connection.Closed += async ex =>
        {
            if (OnConnectionClosed is { } handler)
                await handler(ex);
        };

        connection.Reconnected += async _ =>
        {
            try { await JoinLobbyAsync(); } catch { /* best effort */ }
            if (_lastJoinedTicketId is { } ticketId)
            {
                try { await connection.InvokeAsync(VotingHubMethods.JoinSession, ticketId); } catch { /* best effort */ }
            }
        };

        await connection.StartAsync(ct);
        await JoinLobbyAsync();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<SessionTicketDto>> JoinLobbyAsync()
    {
        EnsureConnected();
        var openSessions = await _connection!.InvokeAsync<List<SessionTicketDto>>(VotingHubMethods.JoinLobby);
        _openSessions = (IReadOnlyList<SessionTicketDto>?)openSessions ?? Array.Empty<SessionTicketDto>();
        return _openSessions;
    }

    /// <inheritdoc />
    public Task OpenSessionAsync(SessionTicketDto ticket)
    {
        EnsureConnected();
        return _connection!.InvokeAsync(VotingHubMethods.OpenSession, ticket);
    }

    /// <inheritdoc />
    public Task JoinSessionAsync(int ticketId)
    {
        EnsureConnected();
        _lastJoinedTicketId = ticketId;
        return _connection!.InvokeAsync(VotingHubMethods.JoinSession, ticketId);
    }

    /// <inheritdoc />
    public Task SubmitVoteAsync(int ticketId, string value)
    {
        EnsureConnected();
        return _connection!.InvokeAsync(VotingHubMethods.SubmitVote, ticketId, value);
    }

    /// <inheritdoc />
    public Task RequestRevealAsync(int ticketId)
    {
        EnsureConnected();
        return _connection!.InvokeAsync(VotingHubMethods.RequestReveal, ticketId);
    }

    /// <inheritdoc />
    public Task RestartVoteAsync(int ticketId)
    {
        EnsureConnected();
        return _connection!.InvokeAsync(VotingHubMethods.RestartVote, ticketId);
    }

    /// <inheritdoc />
    public Task ChangeEstimationTypeAsync(int ticketId, EstimationType estimationType)
    {
        EnsureConnected();
        return _connection!.InvokeAsync(VotingHubMethods.ChangeEstimationType, ticketId, estimationType);
    }

    /// <inheritdoc />
    public Task<SessionResultDto> GetSessionResultAsync(int ticketId)
    {
        EnsureConnected();
        return _connection!.InvokeAsync<SessionResultDto>(VotingHubMethods.GetSessionResult, ticketId);
    }

    /// <inheritdoc />
    public Task EndSessionAsync(int ticketId, SessionOutcomeDto outcome)
    {
        EnsureConnected();
        return _connection!.InvokeAsync(VotingHubMethods.EndSession, ticketId, outcome);
    }

    /// <summary>
    /// Disposes the underlying <see cref="HubConnection"/>, if any. A later <see cref="ConnectAsync"/>
    /// builds a fresh connection.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        if (_connectTask is { IsCompleted: false } inFlightConnect)
        {
            try { await inFlightConnect; } catch { /* disposing anyway */ }
        }

        _connectTask = null;
        _lastJoinedTicketId = null;
        _openSessions = Array.Empty<SessionTicketDto>();

        if (_connection is not null)
        {
            await _connection.DisposeAsync();
            _connection = null;
        }
    }

    private Uri BuildHubUri()
    {
        var hubOrigin = _config.HubUrl;
        return string.IsNullOrWhiteSpace(hubOrigin)
            ? _navigationManager.ToAbsoluteUri(VotingHubRoutes.Estimation)
            : _navigationManager.ToAbsoluteUri($"{hubOrigin.TrimEnd('/')}{VotingHubRoutes.Estimation}");
    }

    private void RegisterHandlers(HubConnection connection)
    {
        connection.On<SessionStateDto>(VotingHubEvents.OnSessionState, async state =>
        {
            if (OnSessionState is { } handler)
                await handler(state);
        });

        connection.On<VoterDto, bool>(VotingHubEvents.OnVoterChanged, async (voter, isRemoved) =>
        {
            if (OnVoterChanged is { } handler)
                await handler(voter, isRemoved);
        });

        connection.On<string, bool>(VotingHubEvents.OnVoteSubmitted, async (userId, hasVoted) =>
        {
            if (OnVoteSubmitted is { } handler)
                await handler(userId, hasVoted);
        });

        connection.On<VoterDto>(VotingHubEvents.OnAdminVoteDetail, async voter =>
        {
            if (OnAdminVoteDetail is { } handler)
                await handler(voter);
        });

        connection.On<List<RoleVoteDto>>(VotingHubEvents.OnRevealed, async roleVotes =>
        {
            if (OnRevealed is { } handler)
                await handler(roleVotes);
        });

        connection.On<int, SessionOutcomeDto>(VotingHubEvents.OnSessionEnded, async (ticketId, outcome) =>
        {
            if (OnSessionEnded is { } handler)
                await handler(ticketId, outcome);
        });

        connection.On<List<SessionTicketDto>>(VotingHubEvents.OnOpenSessions, async openSessions =>
        {
            _openSessions = openSessions;
            if (OnOpenSessions is { } handler)
                await handler(openSessions);
        });

        connection.On<SessionTicketDto>(VotingHubEvents.OnTicketSelected, async ticket =>
        {
            if (OnTicketSelected is { } handler)
                await handler(ticket);
        });
    }

    private void EnsureConnected()
    {
        if (_connection is null || _connection.State != HubConnectionState.Connected)
            throw new InvalidOperationException(
                $"Hub is not connected (state: {_connection?.State.ToString() ?? "null"}). " +
                "Wait for the connection to be restored before invoking hub methods.");
    }
}
