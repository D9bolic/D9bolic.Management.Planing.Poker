using D9bolic.PlanningPoker.Voting.Contracts;

namespace D9bolic.PlanningPoker.UI.Blazor.Client.Services;

/// <summary>
/// Derives the final per-role values of a voting session from its cast votes, with the rules the
/// old PlanningPoker hub used for the <c>EstimationCompleted</c> broadcast:
/// <list type="bullet">
///   <item>Fibonacci: the mean of the numeric votes rounded to the nearest Fibonacci number,
///   with the minimum and maximum vote as the story-point bounds (mode when no vote is numeric).</item>
///   <item>T-shirt: the mode, with the bounds of the matching T-shirt size.</item>
/// </list>
/// The mode breaks ties by the lowest Fibonacci number, then ordinally.
/// </summary>
public static class SessionOutcomeCalculator
{
    private static readonly int[] FibonacciSequence = [1, 2, 3, 5, 8, 13, 21, 34, 55, 89];

    /// <summary>
    /// Builds the outcome for <paramref name="result"/>. Votes that are empty or "0" are ignored;
    /// roles without a real vote get no entry. Roles are ordered by <see cref="TeamRole"/> value.
    /// </summary>
    public static SessionOutcomeDto Calculate(SessionResultDto result, IReadOnlyList<TShirtSizeDto> tShirtSizes)
    {
        var roleOutcomes = result.Votes
            .Where(vote => !string.IsNullOrWhiteSpace(vote.Value) && vote.Value != "0")
            .GroupBy(vote => vote.Role ?? string.Empty)
            .OrderBy(roleGroup => Enum.TryParse<TeamRole>(roleGroup.Key, out var role) ? (int)role : int.MaxValue)
            .ThenBy(roleGroup => roleGroup.Key, StringComparer.Ordinal)
            .Select(roleGroup =>
            {
                var voteValues = roleGroup.Select(vote => vote.Value).ToList();
                return result.EstimationType == EstimationType.TShirt
                    ? BuildTShirtOutcome(roleGroup.Key, voteValues, tShirtSizes)
                    : BuildFibonacciOutcome(roleGroup.Key, voteValues);
            })
            .ToList();

        return new SessionOutcomeDto
        {
            TicketId = result.TicketId,
            EstimationType = result.EstimationType,
            Roles = roleOutcomes,
        };
    }

    /// <summary>
    /// Snaps <paramref name="mean"/> to the nearest value of the planning-poker Fibonacci sequence
    /// (1 2 3 5 8 13 21 34 55 89); ties resolve to the smaller value.
    /// </summary>
    public static int RoundFibonacciToNearest(double mean)
    {
        if (mean <= FibonacciSequence[0]) return FibonacciSequence[0];
        if (mean >= FibonacciSequence[^1]) return FibonacciSequence[^1];

        var closestValue = FibonacciSequence[0];
        var smallestDistance = Math.Abs(mean - FibonacciSequence[0]);
        foreach (var fibonacciValue in FibonacciSequence)
        {
            var distance = Math.Abs(mean - fibonacciValue);
            if (distance < smallestDistance)
            {
                smallestDistance = distance;
                closestValue = fibonacciValue;
            }
        }

        return closestValue;
    }

    /// <summary>
    /// Returns the most frequent value of <paramref name="voteValues"/>; ties break by the lowest
    /// number for Fibonacci and ordinally for T-shirt sizes.
    /// </summary>
    public static string PickMode(IEnumerable<string> voteValues, EstimationType estimationType)
    {
        return voteValues
            .GroupBy(value => value)
            .OrderByDescending(valueGroup => valueGroup.Count())
            .ThenBy(valueGroup => estimationType == EstimationType.Fibonacci
                ? (int.TryParse(valueGroup.Key, out var number) ? number : int.MaxValue)
                : 0)
            .ThenBy(valueGroup => valueGroup.Key, StringComparer.Ordinal)
            .First()
            .Key;
    }

    private static RoleOutcomeDto BuildFibonacciOutcome(string role, IReadOnlyList<string> voteValues)
    {
        var numericVotes = voteValues
            .Select(value => int.TryParse(value, out var number) ? (int?)number : null)
            .Where(number => number.HasValue)
            .Select(number => number!.Value)
            .ToList();

        if (numericVotes.Count == 0)
        {
            return new RoleOutcomeDto
            {
                Role = role,
                EstimationType = EstimationType.Fibonacci,
                Value = PickMode(voteValues, EstimationType.Fibonacci),
            };
        }

        return new RoleOutcomeDto
        {
            Role = role,
            EstimationType = EstimationType.Fibonacci,
            Value = RoundFibonacciToNearest(numericVotes.Average()).ToString(),
            MinPoints = numericVotes.Min(),
            MaxPoints = numericVotes.Max(),
        };
    }

    private static RoleOutcomeDto BuildTShirtOutcome(
        string role,
        IReadOnlyList<string> voteValues,
        IReadOnlyList<TShirtSizeDto> tShirtSizes)
    {
        var modeValue = PickMode(voteValues, EstimationType.TShirt);
        var matchingSize = tShirtSizes.FirstOrDefault(size => string.Equals(size.Name, modeValue, StringComparison.Ordinal));

        return new RoleOutcomeDto
        {
            Role = role,
            EstimationType = EstimationType.TShirt,
            Value = modeValue,
            MinPoints = matchingSize?.MinJiraStoryPoints,
            MaxPoints = matchingSize?.MaxJiraStoryPoints,
        };
    }
}
