namespace D9bolic.PlanningPoker.Voting.Contracts;

/// <summary>
/// One T-shirt size option shipped with a <see cref="SessionTicketDto"/> so voters can render
/// the deck without calling the PlanningPoker REST API.
/// </summary>
public sealed record TShirtSizeDto
{
    /// <summary>Short code used as the vote value, e.g. "M".</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Human-readable label shown on the vote button.</summary>
    public string? DisplayName { get; init; }

    /// <summary>Jira story points this size maps to.</summary>
    public int JiraStoryPoints { get; init; }

    /// <summary>Lower bound of the Jira story-point range for this size.</summary>
    public int MinJiraStoryPoints { get; init; }

    /// <summary>Upper bound of the Jira story-point range for this size.</summary>
    public int MaxJiraStoryPoints { get; init; }
}
