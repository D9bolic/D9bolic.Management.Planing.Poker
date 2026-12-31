namespace D9bolic.PlanningPoker.UI.Blazor.Client.Services;

/// <summary>
/// Strategy for obtaining the bearer token used by the SignalR hub handshake.
/// WASM client uses <c>BrowserHubAccessTokenProvider</c>, which fetches the token
/// via same-origin GET /api/auth/token. Server circuits (e.g., Scope) may register
/// their own provider.
/// </summary>
public interface IHubAccessTokenProvider
{
    Task<string?> GetAccessTokenAsync();
}
