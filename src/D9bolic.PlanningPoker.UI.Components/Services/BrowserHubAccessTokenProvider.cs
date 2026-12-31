using D9bolic.Identity.Client.Stores;
using System.Net.Http.Json;

namespace D9bolic.PlanningPoker.UI.Blazor.Client.Services;

/// <summary>
/// WASM-side access-token provider. Reads from <see cref="IBrowserTokenStore"/>; on a
/// miss/expiry, fetches a fresh token from the host's same-origin GET /api/auth/token
/// relay endpoint and caches it back into the store.
/// </summary>
public sealed class BrowserHubAccessTokenProvider : IHubAccessTokenProvider
{
    private readonly IBrowserTokenStore _store;
    private readonly HttpClient _hostClient;

    public BrowserHubAccessTokenProvider(
        IBrowserTokenStore store,
        HttpClient hostClient)
    {
        _store = store;
        _hostClient = hostClient;
    }

    public async Task<string?> GetAccessTokenAsync()
    {
        if (!string.IsNullOrEmpty(_store.AccessToken) && !_store.IsExpired)
            return _store.AccessToken;

        try
        {
            var resp = await _hostClient.GetFromJsonAsync<TokenResponse>("api/auth/token");
            if (resp is not null)
            {
                _store.SetToken(resp.access_token, resp.expires_in);
                return resp.access_token;
            }
        }
        catch
        {
            // Relay endpoint unreachable (no BaseAddress on server-side circuit, or 401).
            // Returning the cached token (possibly null) lets the hub surface the correct 401.
        }

        return _store.AccessToken;
    }

    private record TokenResponse(string access_token, int expires_in);
}
