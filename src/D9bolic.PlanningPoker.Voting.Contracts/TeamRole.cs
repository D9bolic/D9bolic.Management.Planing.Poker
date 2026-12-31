namespace D9bolic.PlanningPoker.Voting.Contracts;

/// <summary>
/// Team role a voter estimates as. Mirrors <c>D9bolic.Authorization.TeamRole</c> value for value
/// so the contracts stay dependency-free while the numeric JSON value stays wire-compatible.
/// </summary>
public enum TeamRole
{
    /// <summary>Business analyst.</summary>
    BA = 0,

    /// <summary>Developer.</summary>
    Dev = 1,

    /// <summary>Manual QA.</summary>
    QA = 2,

    /// <summary>DevOps engineer.</summary>
    DevOps = 3,

    /// <summary>Automation QA.</summary>
    AQA = 4,
}
