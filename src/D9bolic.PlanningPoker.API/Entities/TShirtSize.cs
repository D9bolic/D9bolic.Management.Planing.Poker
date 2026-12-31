using D9bolic.EntityFramework.DbContextScope.Interfaces;

namespace D9bolic.PlanningPoker.API.Entities;

/// <summary>
/// A single T-shirt size entry used when estimation type is <see cref="EstimationType.TShirt"/>.
/// Maps to [dbo].[TShirtSize].
/// </summary>
public class TShirtSize : IEntity
{
    public int Id { get; set; }

    /// <summary>Short code, e.g. "XS", "S", "M", "L", "XL".</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Human-readable label shown in the UI.</summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Number of Jira story points this size maps to.</summary>
    public int JiraStoryPoints { get; set; }

    /// <summary>Minimum Jira story points for the range this size represents.</summary>
    public int MinJiraStoryPoints { get; set; }

    /// <summary>Maximum Jira story points for the range this size represents.</summary>
    public int MaxJiraStoryPoints { get; set; }
}
