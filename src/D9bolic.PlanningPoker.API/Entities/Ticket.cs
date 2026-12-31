using System.ComponentModel.DataAnnotations;
using D9bolic.EntityFramework.DbContextScope.Interfaces;

namespace D9bolic.PlanningPoker.API.Entities;

/// <summary>
/// A Jira ticket that can be estimated during a planning-poker session.
/// Maps to [dbo].[Ticket].
/// </summary>
public class Ticket : IEntity
{
    public int Id { get; set; }

    /// <summary>Jira issue key, e.g. "PROJ-123". Must be unique.</summary>
    public string JiraTicketId { get; set; } = string.Empty;

    /// <summary>
    /// Human-readable Jira issue key, e.g. "PROJ-123".
    /// Populated from the Scope sync job and used for the Jira browse link.
    /// Falls back to empty string for tickets created before migration 002.
    /// </summary>
    public string JiraTicketKey { get; set; } = string.Empty;

    /// <summary>Summary/title of the Jira issue (no key prefix).</summary>
    public string JiraTicketName { get; set; } = string.Empty;

    /// <summary>Priority label from Jira (e.g. "High", "Medium").</summary>
    public string JiraTicketPriority { get; set; } = string.Empty;

    /// <summary>Which estimation scale this ticket uses.</summary>
    public EstimationType EstimationType { get; set; }

    /// <summary>
    /// The agreed final estimate (e.g. "5", "M").
    /// Null until the team reaches consensus and an admin saves the estimate.
    /// </summary>
    public string? Estimation { get; set; }

    /// <summary>
    /// The SSO subject identifier (sub claim) of the user who owns this ticket.
    /// Populated by the Scope push job from ScopeUser.SubjectId.
    /// Null for tickets created before migration 005 or tickets without a known owner.
    /// Used to route per-user planning-poker queues.
    /// </summary>
    [MaxLength(450)]
    public string? OwnerSubjectId { get; set; }
}
