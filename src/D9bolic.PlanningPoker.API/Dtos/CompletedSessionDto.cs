using D9bolic.PlanningPoker.API.Entities;

namespace D9bolic.PlanningPoker.API.Dtos;

/// <summary>
/// Response of <c>POST /Estimations/Sessions/{ticketId}/Complete</c>: the per-role estimates
/// that were persisted. Field names match the voting hub's <c>SessionOutcomeDto</c> so the
/// head UI can pass them to <c>EndSession</c> unchanged.
/// </summary>
public sealed record CompletedSessionDto
{
    /// <summary>Local PP ticket id.</summary>
    public int TicketId { get; init; }

    /// <summary>Estimation scale of the saved values.</summary>
    public EstimationType EstimationType { get; init; } = EstimationType.Fibonacci;

    /// <summary>One saved estimate per role.</summary>
    public IReadOnlyList<CompletedRoleEstimateDto> Roles { get; init; } = Array.Empty<CompletedRoleEstimateDto>();
}

/// <summary>
/// One persisted per-role estimate inside a <see cref="CompletedSessionDto"/>.
/// </summary>
public sealed record CompletedRoleEstimateDto
{
    /// <summary>Team role name (e.g. "Dev").</summary>
    public string Role { get; init; } = string.Empty;

    /// <summary>Estimation scale of <see cref="Value"/>.</summary>
    public EstimationType EstimationType { get; init; } = EstimationType.Fibonacci;

    /// <summary>Saved value ("5", "M").</summary>
    public string Value { get; init; }

    /// <summary>Lower story-point bound; set for T-shirt sizes only.</summary>
    public int? MinPoints { get; init; }

    /// <summary>Upper story-point bound; set for T-shirt sizes only.</summary>
    public int? MaxPoints { get; init; }
}
