namespace D9bolic.PlanningPoker.Voting.Contracts;

/// <summary>
/// Full snapshot of an open voting session, pushed via <see cref="VotingHubEvents.OnSessionState"/>
/// on join, restart and estimation-type change.
/// </summary>
public sealed record SessionStateDto
{
    /// <summary>Ticket id (session key).</summary>
    public int TicketId { get; init; }

    /// <summary>Current status of the session.</summary>
    public SessionStatus Status { get; init; } = SessionStatus.Voting;

    /// <summary>Voters grouped by role, ordered by role value.</summary>
    public IReadOnlyList<RoleVoteDto> Roles { get; init; } = Array.Empty<RoleVoteDto>();

    /// <summary>Estimation scale currently in use.</summary>
    public EstimationType EstimationType { get; init; } = EstimationType.Fibonacci;

    /// <summary>Ticket info the session was opened with (its <see cref="SessionTicketDto.EstimationType"/> tracks <see cref="EstimationType"/>).</summary>
    public SessionTicketDto? Ticket { get; init; }
}
