namespace D9bolic.PlanningPoker.API.Hub;

/// <summary>
/// Utility methods for Fibonacci-scale estimation rounding.
///
/// The standard planning-poker Fibonacci sequence used here:
///   1, 2, 3, 5, 8, 13, 21, 34, 55, 89
///
/// When voters in a role disagree, we compute the mean and snap it to the
/// nearest Fibonacci number.  This matches the business rule expected by Scope.API:
/// a single deterministic SP value that fits the agreed scale.
/// </summary>
public static class FibonacciHelper
{
    /// <summary>
    /// Planning-poker Fibonacci sequence (ascending).
    /// 0 is excluded — a vote of "0" means "no vote" and is filtered before aggregation.
    /// </summary>
    private static readonly IReadOnlyList<int> FibonacciSequence =
    [
        1, 2, 3, 5, 8, 13, 21, 34, 55, 89
    ];

    /// <summary>
    /// Rounds <paramref name="mean"/> to the closest value in <see cref="FibonacciSequence"/>.
    /// Ties (equidistant between two Fibonacci numbers) resolve to the smaller value,
    /// consistent with the existing PickMode tie-break rule that favours lower numbers.
    /// </summary>
    public static int RoundToNearest(double mean)
    {
        // Guard: values below 1 snap to 1; values above 89 snap to 89.
        if (mean <= FibonacciSequence[0])
            return FibonacciSequence[0];

        if (mean >= FibonacciSequence[^1])
            return FibonacciSequence[^1];

        int closestFibonacciValue = FibonacciSequence[0];
        double smallestDistance = Math.Abs(mean - FibonacciSequence[0]);

        foreach (var fibValue in FibonacciSequence)
        {
            var distance = Math.Abs(mean - fibValue);
            // Strictly less-than: ties stay with the already-set (smaller) value.
            if (distance < smallestDistance)
            {
                smallestDistance = distance;
                closestFibonacciValue = fibValue;
            }
        }

        return closestFibonacciValue;
    }
}
