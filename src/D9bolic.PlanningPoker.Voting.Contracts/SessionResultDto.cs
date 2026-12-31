namespace D9bolic.PlanningPoker.Voting.Contracts;

/// <summary>
/// Non-destructive read of the votes cast in an open session, returned by
/// <see cref="VotingHubMethods.GetSessionResult"/>. Only real votes are included
/// (empty values and "0" mean "no vote" and are skipped).
/// </summary>
public sealed record SessionResultDto
{
    /// <summary>Ticket id (session key).</summary>
    public int TicketId { get; init; }

    /// <summary>Estimation scale the votes were cast on.</summary>
    public EstimationType EstimationType { get; init; } = EstimationType.Fibonacci;

    /// <summary>Whether the votes had already been revealed when the result was read.</summary>
    public bool IsRevealed { get; init; }

    /// <summary>Cast votes.</summary>
    public IReadOnlyList<VoteResultDto> Votes { get; init; } = Array.Empty<VoteResultDto>();
}
