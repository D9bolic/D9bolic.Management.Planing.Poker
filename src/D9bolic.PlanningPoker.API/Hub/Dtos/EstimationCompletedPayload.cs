using D9bolic.Authorization;
using D9bolic.PlanningPoker.API.Entities;

namespace D9bolic.PlanningPoker.API.Hub.Dtos;

/// <summary>
/// Push payload broadcast on the <c>EstimationCompleted</c> SignalR event
/// after the admin saves the final estimate for a ticket.
///
/// One <see cref="EstimationCompletedRoleResult"/> entry is produced per team role
/// that has at least one valid (non-zero, non-empty) vote.
/// </summary>
public sealed record EstimationCompletedPayload(
    /// <summary>Jira issue key or numeric ID of the estimated ticket.</summary>
    string JiraTicketId,

    /// <summary>Per-role aggregated estimation results.</summary>
    IReadOnlyList<EstimationCompletedRoleResult> Roles);

/// <summary>
/// Aggregated estimation result for a single team role.
///
/// For <c>Fibonacci</c> sessions where votes differ, <see cref="Min"/> and <see cref="Max"/>
/// carry the extremes and <see cref="StoryPoints"/> is the closest Fibonacci number to
/// the mean.  When all voters agreed on the same value Min == Max == StoryPoints.
///
/// For <c>TShirt</c> sessions the mode is chosen (same as the classic flow) and
/// story-point fields are null — Scope resolves points via the <see cref="Value"/> label.
/// </summary>
public sealed record EstimationCompletedRoleResult(
    TeamRole Role,
    EstimationType EstimationType,

    /// <summary>
    /// The agreed or averaged estimate value (e.g. "5", "8", "M").
    /// For Fibonacci this is the Fibonacci-rounded mean expressed as a string.
    /// </summary>
    string Value,

    /// <summary>
    /// For Fibonacci: the rounded Fibonacci story points.
    /// For TShirt: null — Scope resolves via <c>TShirtSize</c> lookup from <see cref="Value"/>.
    /// </summary>
    int? StoryPoints,

    /// <summary>Minimum raw vote cast for Fibonacci rounds; null for TShirt.</summary>
    int? Min,

    /// <summary>Maximum raw vote cast for Fibonacci rounds; null for TShirt.</summary>
    int? Max);
