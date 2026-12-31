namespace D9bolic.PlanningPoker.Voting.Contracts;

/// <summary>
/// Route of the voting hub on the voter site (VM).
/// </summary>
public static class VotingHubRoutes
{
    /// <summary>Hub path relative to the voter site origin.</summary>
    public const string Estimation = "/hubs/estimation";
}

/// <summary>
/// Client-to-server method names of the voting hub.
/// </summary>
public static class VotingHubMethods
{
    /// <summary><c>JoinLobby() : IReadOnlyList&lt;SessionTicketDto&gt;</c>. Joins the lobby group; returns the open sessions and also pushes them via <see cref="VotingHubEvents.OnOpenSessions"/> to the caller.</summary>
    public const string JoinLobby = nameof(JoinLobby);

    /// <summary><c>OpenSession(SessionTicketDto)</c>, Admin/Lead. Creates (or refreshes the ticket info of) the in-memory session and broadcasts <see cref="VotingHubEvents.OnTicketSelected"/> and <see cref="VotingHubEvents.OnOpenSessions"/> to the lobby.</summary>
    public const string OpenSession = nameof(OpenSession);

    /// <summary><c>JoinSession(int ticketId)</c>. Joins an open session; the role comes from Capacity. Fails when the session is not open.</summary>
    public const string JoinSession = nameof(JoinSession);

    /// <summary><c>SubmitVote(int ticketId, string value)</c>. Empty or "0" is ignored.</summary>
    public const string SubmitVote = nameof(SubmitVote);

    /// <summary><c>RequestReveal(int ticketId)</c>, Admin/Lead.</summary>
    public const string RequestReveal = nameof(RequestReveal);

    /// <summary><c>RestartVote(int ticketId)</c>, Admin/Lead.</summary>
    public const string RestartVote = nameof(RestartVote);

    /// <summary><c>ChangeEstimationType(int ticketId, EstimationType estimationType)</c>, Admin/Lead. In-memory only: the head UI persists the type through the PP REST API.</summary>
    public const string ChangeEstimationType = nameof(ChangeEstimationType);

    /// <summary><c>GetSessionResult(int ticketId) : SessionResultDto</c>, Admin/Lead. Non-destructive.</summary>
    public const string GetSessionResult = nameof(GetSessionResult);

    /// <summary><c>EndSession(int ticketId, SessionOutcomeDto outcome)</c>, Admin/Lead. Removes the session, sends <see cref="VotingHubEvents.OnSessionEnded"/> to its group and refreshes the lobby.</summary>
    public const string EndSession = nameof(EndSession);
}

/// <summary>
/// Server-to-client event names of the voting hub, with their payloads.
/// </summary>
public static class VotingHubEvents
{
    /// <summary><c>(IReadOnlyList&lt;SessionTicketDto&gt; openSessions)</c> to the caller on JoinLobby and to the lobby whenever the set of open sessions changes.</summary>
    public const string OnOpenSessions = nameof(OnOpenSessions);

    /// <summary><c>(SessionTicketDto ticket)</c> to the lobby when a session is opened.</summary>
    public const string OnTicketSelected = nameof(OnTicketSelected);

    /// <summary><c>(SessionStateDto state)</c> to the caller on join, and to the session after restart or type change (admins get the admin view).</summary>
    public const string OnSessionState = nameof(OnSessionState);

    /// <summary><c>(VoterDto voter, bool isRemoved)</c> to the session when a voter joins or leaves.</summary>
    public const string OnVoterChanged = nameof(OnVoterChanged);

    /// <summary><c>(string userId, bool hasVoted)</c> to the session when a vote is cast.</summary>
    public const string OnVoteSubmitted = nameof(OnVoteSubmitted);

    /// <summary><c>(VoterDto voter)</c> with the vote value, to the session's admins only.</summary>
    public const string OnAdminVoteDetail = nameof(OnAdminVoteDetail);

    /// <summary><c>(IReadOnlyList&lt;RoleVoteDto&gt; roles)</c> to the session on reveal, with all vote values.</summary>
    public const string OnRevealed = nameof(OnRevealed);

    /// <summary><c>(int ticketId, SessionOutcomeDto outcome)</c> to the session when the admin ends it.</summary>
    public const string OnSessionEnded = nameof(OnSessionEnded);
}
