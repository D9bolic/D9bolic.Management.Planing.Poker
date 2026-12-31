namespace D9bolic.PlanningPoker.Voting.Contracts;

/// <summary>
/// Server-side status of an open voting session.
/// </summary>
public enum SessionStatus
{
    /// <summary>Voting is in progress; vote values are hidden from non-admins.</summary>
    Voting = 1,

    /// <summary>Votes have been revealed to every participant.</summary>
    Revealed = 2,
}
