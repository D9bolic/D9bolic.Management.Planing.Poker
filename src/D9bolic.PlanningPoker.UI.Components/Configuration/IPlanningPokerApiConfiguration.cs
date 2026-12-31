using D9bolic.Generator.Configuration.Sources.AppSettings;

namespace D9bolic.PlanningPoker.UI.Blazor.Client.Configuration;

/// <summary>
/// URLs the Planning Poker UI components talk to.
/// </summary>
public interface IPlanningPokerApiConfiguration
{
    /// <summary>
    /// Base URL of the local PlanningPoker REST API (tickets, T-shirt sizes, session completion).
    /// May be relative to the host origin (e.g. <c>/proxy/planningpoker</c>).
    /// </summary>
    [AppSetting("API:URL:PlanningPoker")] string ApiUrl { get; }

    /// <summary>
    /// Origin of the voter site that hosts the voting SignalR hub (e.g. <c>https://<D9bolic-VM-IP>:7921</c>).
    /// The hub path <c>/hubs/estimation</c> is appended. Empty means the host's own origin.
    /// </summary>
    [AppSetting("API:URL:PlanningPokerHub")] string HubUrl { get; }
}
