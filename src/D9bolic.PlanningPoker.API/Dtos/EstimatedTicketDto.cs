using D9bolic.Authorization;
using D9bolic.PlanningPoker.API.Entities;

namespace D9bolic.PlanningPoker.API.Dtos;

/// <summary>
/// Returned by <c>GET /Tickets/Estimated</c>.
/// Carries the Jira identity + the per-role estimation rows that need to be
/// pushed to Jira and the Scope DB by the Scope.API pull job.
/// </summary>
public sealed class EstimatedTicketDto
{
    public int Id { get; set; }

    public string JiraTicketId { get; set; } = string.Empty;

    public string JiraTicketKey { get; set; } = string.Empty;

    public string JiraTicketName { get; set; } = string.Empty;

    public EstimationType EstimationType { get; set; }

    /// <summary>Per-role estimation rows (zero/empty rows already filtered out).</summary>
    public IReadOnlyList<EstimatedTicketRoleDto> Estimations { get; set; } = Array.Empty<EstimatedTicketRoleDto>();
}

public sealed class EstimatedTicketRoleDto
{
    public TeamRole? Role { get; set; }
    public EstimationType EstimationType { get; set; }
    public string? Value { get; set; }
    public int? MinPoints { get; set; }
    public int? MaxPoints { get; set; }
}
