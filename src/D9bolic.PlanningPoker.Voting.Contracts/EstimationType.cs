namespace D9bolic.PlanningPoker.Voting.Contracts;

/// <summary>
/// Estimation scale used by a voting session. Numeric values match the PlanningPoker API
/// <c>EstimationType</c> enum so the value round-trips unchanged over SignalR and REST.
/// </summary>
public enum EstimationType
{
    /// <summary>Fibonacci story-point deck.</summary>
    Fibonacci = 1,

    /// <summary>T-shirt sizes (deck taken from <see cref="SessionTicketDto.TShirtSizes"/>).</summary>
    TShirt = 2,
}
