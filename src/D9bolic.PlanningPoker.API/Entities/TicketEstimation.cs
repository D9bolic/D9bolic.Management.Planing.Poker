using System.ComponentModel.DataAnnotations.Schema;
using D9bolic.Authorization;
using D9bolic.EntityFramework.DbContextScope.Interfaces;

namespace D9bolic.PlanningPoker.API.Entities;

/// <summary>
/// Per-role estimation for a ticket recorded after a planning-poker session.
/// Maps to [dbo].[TicketEstimation].
///
/// Role=null means a single undifferentiated estimate (legacy rows migrated from
/// Ticket.Estimation, or the Jira-read "already estimated" marker written by
/// <c>UpsertJiraEstimated</c>).
/// </summary>
[Table("TicketEstimation")]
public class TicketEstimation : IEntity
{
    public int Id { get; set; }

    public int TicketId { get; set; }

    /// <summary>
    /// Null for the legacy/single-value row; set to the specific team role otherwise.
    /// </summary>
    public TeamRole? Role { get; set; }

    /// <summary>Estimation scale that was active when this row was recorded.</summary>
    public EstimationType EstimationType { get; set; }

    /// <summary>
    /// The agreed estimate value (e.g. "5", "8", "M", "L").
    /// Null when the row is a Jira-read marker without a concrete value.
    /// </summary>
    public string? Value { get; set; }

    /// <summary>
    /// Minimum story-point equivalent. Populated only for T-shirt estimates;
    /// derived from <c>TShirtSize.MinJiraStoryPoints</c>.
    /// </summary>
    public int? MinPoints { get; set; }

    /// <summary>
    /// Maximum story-point equivalent. Populated only for T-shirt estimates;
    /// derived from <c>TShirtSize.MaxJiraStoryPoints</c>.
    /// </summary>
    public int? MaxPoints { get; set; }
}
