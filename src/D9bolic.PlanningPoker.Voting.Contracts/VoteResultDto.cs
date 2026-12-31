namespace D9bolic.PlanningPoker.Voting.Contracts;

/// <summary>
/// One cast vote inside a <see cref="SessionResultDto"/>.
/// </summary>
public sealed record VoteResultDto
{
    /// <summary>Identity subject (sub claim) of the voter.</summary>
    public string UserId { get; init; } = string.Empty;

    /// <summary>Display name of the voter.</summary>
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>Team role name as text (<see cref="TeamRole"/> member name, e.g. "Dev"); null when unknown.</summary>
    public string? Role { get; init; }

    /// <summary>The vote value ("5", "M", "?").</summary>
    public string Value { get; init; } = string.Empty;
}
