namespace D9bolic.PlanningPoker.Voting.Contracts;

/// <summary>
/// Everything voters need to know about the ticket being estimated. Sent by the head UI in
/// <see cref="VotingHubMethods.OpenSession"/> and relayed by the voting hub to the lobby,
/// so no voter ever calls the PlanningPoker REST API.
/// </summary>
public sealed record SessionTicketDto
{
    /// <summary>PlanningPoker DB ticket id; also the session key on the voting hub.</summary>
    public int TicketId { get; init; }

    /// <summary>Jira issue key, e.g. "PROJ-123".</summary>
    public string Key { get; init; } = string.Empty;

    /// <summary>Jira issue summary.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Browse link to the Jira issue, when known.</summary>
    public string? Url { get; init; }

    /// <summary>Estimation scale the session starts with.</summary>
    public EstimationType EstimationType { get; init; } = EstimationType.Fibonacci;

    /// <summary>T-shirt deck; required when <see cref="EstimationType"/> is <see cref="EstimationType.TShirt"/> (or may be switched to it).</summary>
    public IReadOnlyList<TShirtSizeDto> TShirtSizes { get; init; } = Array.Empty<TShirtSizeDto>();
}
