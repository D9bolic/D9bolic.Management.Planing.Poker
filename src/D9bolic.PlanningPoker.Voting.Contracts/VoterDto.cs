namespace D9bolic.PlanningPoker.Voting.Contracts;

/// <summary>
/// Snapshot of a single voter sent by the voting hub.
/// <see cref="VoteValue"/> is null for non-admins until the session is revealed.
/// </summary>
public sealed record VoterDto
{
    /// <summary>Identity subject (sub claim) of the voter.</summary>
    public string UserId { get; init; } = string.Empty;

    /// <summary>Display name shown in the voters grid.</summary>
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>Team role resolved from Capacity.</summary>
    public TeamRole Role { get; init; }

    /// <summary>True once the voter has cast a vote in the current round.</summary>
    public bool HasVoted { get; init; }

    /// <summary>The vote value, or null when hidden or not cast.</summary>
    public string? VoteValue { get; init; }
}
