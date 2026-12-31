using D9bolic.PlanningPoker.Voting.Contracts;

namespace D9bolic.PlanningPoker.UI.Blazor.Client.Models.Session;

/// <summary>
/// Body of <c>POST /Estimations/Sessions/{ticketId}/Complete</c> on the local PlanningPoker API
/// (server type <c>D9bolic.PlanningPoker.API.Dtos.CompleteSessionRequest</c>). Serialized with
/// the web JSON defaults (camelCase, enums as numbers).
/// </summary>
public sealed record SessionCompletionRequest
{
    /// <summary>Estimation scale the votes were cast on.</summary>
    public EstimationType EstimationType { get; init; } = EstimationType.Fibonacci;

    /// <summary>Votes read from the voting hub via <see cref="VotingHubMethods.GetSessionResult"/>.</summary>
    public IReadOnlyList<SessionCompletionVote> Votes { get; init; } = Array.Empty<SessionCompletionVote>();

    /// <summary>
    /// Optional admin-chosen per-role values that override the server's majority vote. The head UI
    /// has no override control, so it sends an empty list and the server applies its own rules.
    /// </summary>
    public IReadOnlyList<SessionCompletionRoleValue> FinalValues { get; init; } = Array.Empty<SessionCompletionRoleValue>();

    /// <summary>Builds the request from the hub's session result.</summary>
    public static SessionCompletionRequest FromSessionResult(SessionResultDto sessionResult) => new()
    {
        EstimationType = sessionResult.EstimationType,
        Votes = sessionResult.Votes
            .Select(vote => new SessionCompletionVote
            {
                UserId = vote.UserId,
                DisplayName = vote.DisplayName,
                Role = vote.Role ?? string.Empty,
                Value = vote.Value,
            })
            .ToList(),
    };
}

/// <summary>One cast vote inside a <see cref="SessionCompletionRequest"/>.</summary>
public sealed record SessionCompletionVote
{
    /// <summary>Identity subject (sub claim) of the voter.</summary>
    public string UserId { get; init; } = string.Empty;

    /// <summary>Display name of the voter.</summary>
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>Team role name, e.g. "Dev".</summary>
    public string Role { get; init; } = string.Empty;

    /// <summary>The vote value ("5", "M").</summary>
    public string Value { get; init; } = string.Empty;
}

/// <summary>Admin-chosen final value for one role inside a <see cref="SessionCompletionRequest"/>.</summary>
public sealed record SessionCompletionRoleValue
{
    /// <summary>Team role name, e.g. "Dev".</summary>
    public string Role { get; init; } = string.Empty;

    /// <summary>Final value for the role ("5", "M").</summary>
    public string Value { get; init; } = string.Empty;
}
