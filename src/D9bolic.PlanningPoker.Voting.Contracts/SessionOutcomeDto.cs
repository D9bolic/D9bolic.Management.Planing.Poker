namespace D9bolic.PlanningPoker.Voting.Contracts;

/// <summary>
/// Final per-role values of a session, passed by the head UI to
/// <see cref="VotingHubMethods.EndSession"/> after a successful save and relayed to voters in
/// <see cref="VotingHubEvents.OnSessionEnded"/>.
/// </summary>
public sealed record SessionOutcomeDto
{
    /// <summary>Ticket id (session key).</summary>
    public int TicketId { get; init; }

    /// <summary>Estimation scale of the final values.</summary>
    public EstimationType EstimationType { get; init; } = EstimationType.Fibonacci;

    /// <summary>One final value per role.</summary>
    public IReadOnlyList<RoleOutcomeDto> Roles { get; init; } = Array.Empty<RoleOutcomeDto>();
}

/// <summary>
/// Final value for one role; same fields as the old hub's <c>OnSessionEnded</c> estimation rows.
/// </summary>
public sealed record RoleOutcomeDto
{
    /// <summary>Team role name as text (<see cref="TeamRole"/> member name, e.g. "Dev").</summary>
    public string Role { get; init; } = string.Empty;

    /// <summary>Estimation scale of <see cref="Value"/>.</summary>
    public EstimationType EstimationType { get; init; } = EstimationType.Fibonacci;

    /// <summary>Final value ("5", "M").</summary>
    public string? Value { get; init; }

    /// <summary>Lower story-point bound (T-shirt sizes or Fibonacci min vote), when known.</summary>
    public int? MinPoints { get; init; }

    /// <summary>Upper story-point bound (T-shirt sizes or Fibonacci max vote), when known.</summary>
    public int? MaxPoints { get; init; }
}
