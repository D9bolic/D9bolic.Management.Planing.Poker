using D9bolic.PlanningPoker.API.Entities;

namespace D9bolic.PlanningPoker.API.Dtos;

/// <summary>
/// Request body for <c>POST /Estimations/Sessions/{ticketId}/Complete</c>.
/// Carries the votes read from the voting hub (<c>GetSessionResult</c>) plus optional
/// per-role final values chosen by the admin.
/// </summary>
public sealed record CompleteSessionRequest
{
    /// <summary>Estimation scale the votes were cast on.</summary>
    public EstimationType EstimationType { get; init; } = EstimationType.Fibonacci;

    /// <summary>
    /// Votes cast in the session. Empty values and "0" mean "no vote" and are ignored;
    /// votes whose role is missing or unknown are ignored as well.
    /// </summary>
    public IReadOnlyList<CompleteSessionVote> Votes { get; init; } = Array.Empty<CompleteSessionVote>();

    /// <summary>
    /// Optional per-role final values. When a role has an entry here, its value replaces the
    /// majority vote computed from <see cref="Votes"/>; a role listed here without votes is saved too.
    /// </summary>
    public IReadOnlyList<CompleteSessionRoleValue> FinalValues { get; init; }
}

/// <summary>
/// One cast vote inside a <see cref="CompleteSessionRequest"/>.
/// </summary>
public sealed record CompleteSessionVote
{
    /// <summary>Identity subject (sub claim) of the voter.</summary>
    public string UserId { get; init; } = string.Empty;

    /// <summary>Display name of the voter.</summary>
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>Team role name (e.g. "Dev", "QA"); a numeric role value is accepted too.</summary>
    public string Role { get; init; }

    /// <summary>The vote value ("5", "M").</summary>
    public string Value { get; init; } = string.Empty;
}

/// <summary>
/// Admin-chosen final value for one role inside a <see cref="CompleteSessionRequest"/>.
/// </summary>
public sealed record CompleteSessionRoleValue
{
    /// <summary>Team role name (e.g. "Dev", "QA"); a numeric role value is accepted too.</summary>
    public string Role { get; init; } = string.Empty;

    /// <summary>Final value for the role ("5", "M").</summary>
    public string Value { get; init; } = string.Empty;
}
