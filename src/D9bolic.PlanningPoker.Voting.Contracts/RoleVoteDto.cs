namespace D9bolic.PlanningPoker.Voting.Contracts;

/// <summary>
/// All voters sharing the same <see cref="TeamRole"/> in a session snapshot.
/// </summary>
public sealed record RoleVoteDto
{
    /// <summary>The role shared by <see cref="Voters"/>.</summary>
    public TeamRole Role { get; init; }

    /// <summary>Voters estimating as <see cref="Role"/>.</summary>
    public IReadOnlyList<VoterDto> Voters { get; init; } = Array.Empty<VoterDto>();
}
