using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace D9bolic.PlanningPoker.API.Hub;

/// <summary>
/// SignalR hub that publishes <c>EstimationCompleted</c> events to S2S subscribers
/// once the admin saves the final estimate for a ticket
/// (<c>POST /Estimations/Sessions/{ticketId}/Complete</c>).
///
/// Auth: <see cref="Configuration.S2SClientPolicy"/>: an OpenIddict-validated bearer token whose
/// <c>client_id</c> is in <c>PlanningPoker:S2S:AllowedClientIds</c> (default <c>scope-to-planningpoker</c>).
/// The hub itself carries no client-to-server methods — it is broadcast-only.
/// Clients (e.g. Scope.API) connect once and listen for push events instead of
/// polling, falling back to the existing <c>EstimatedTicketsPullJob</c> for resilience.
///
/// Group vs. all-broadcast: we broadcast to All (no group filtering) because the
/// only expected subscriber is the single Scope.API instance.  If multi-tenant
/// subscribers are added later, introduce a named group per subscriber scope.
/// </summary>
[Authorize(Policy = Configuration.S2SClientPolicy.PolicyName)]
public class EstimationCompletedHub : Microsoft.AspNetCore.SignalR.Hub
{
    // No client-invokable hub methods — this hub is receive-only for subscribers.
}
