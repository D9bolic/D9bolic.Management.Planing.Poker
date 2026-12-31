using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using D9bolic.PlanningPoker.UI.Blazor.Client.Models.Session;
using D9bolic.PlanningPoker.Voting.Contracts;
using IPlanningPokerApiSettings = D9bolic.PlanningPoker.API.Client.IApiSettings;

namespace D9bolic.PlanningPoker.UI.Blazor.Client.Services;

/// <summary>
/// Calls <c>POST /Estimations/Sessions/{ticketId}/Complete</c> on the local PlanningPoker API,
/// which persists the session result and notifies Scope.
/// </summary>
public interface ISessionCompletionClient
{
    /// <summary>
    /// Posts <paramref name="request"/> for <paramref name="ticketId"/>. Throws
    /// <see cref="HttpRequestException"/> on a non-success status. Returns the persisted per-role
    /// estimates (server <c>CompletedSessionDto</c>, same JSON shape as <see cref="SessionOutcomeDto"/>),
    /// or <c>null</c> when the response carries no usable body.
    /// </summary>
    Task<SessionOutcomeDto?> CompleteAsync(int ticketId, SessionCompletionRequest request, CancellationToken ct = default);
}

/// <summary>
/// Typed <see cref="HttpClient"/> wrapper for the session completion endpoint. It uses the
/// PlanningPoker API <see cref="HttpClient"/> registered for the generated client and the same
/// bearer token source as the hub connection.
/// </summary>
public sealed class SessionCompletionClient : ISessionCompletionClient
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    private readonly IPlanningPokerApiSettings _apiSettings;
    private readonly IHubAccessTokenProvider _tokenProvider;

    /// <summary>Creates the client over the PlanningPoker API settings and token provider.</summary>
    public SessionCompletionClient(IPlanningPokerApiSettings apiSettings, IHubAccessTokenProvider tokenProvider)
    {
        _apiSettings = apiSettings;
        _tokenProvider = tokenProvider;
    }

    /// <inheritdoc />
    public async Task<SessionOutcomeDto?> CompleteAsync(int ticketId, SessionCompletionRequest request, CancellationToken ct = default)
    {
        var httpClient = _apiSettings.HttpClient;
        var baseAddress = httpClient.BaseAddress?.ToString().TrimEnd('/')
            ?? throw new InvalidOperationException("The PlanningPoker API client has no base address (API:URL:PlanningPoker).");

        using var httpRequest = new HttpRequestMessage(
            HttpMethod.Post,
            new Uri($"{baseAddress}/Estimations/Sessions/{ticketId}/Complete"))
        {
            Content = JsonContent.Create(request, options: SerializerOptions),
        };

        var accessToken = await _tokenProvider.GetAccessTokenAsync();
        if (!string.IsNullOrEmpty(accessToken))
            httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await httpClient.SendAsync(httpRequest, ct);
        if (!response.IsSuccessStatusCode)
        {
            var responseBody = await response.Content.ReadAsStringAsync(ct);
            var detail = string.IsNullOrWhiteSpace(responseBody)
                ? string.Empty
                : $": {(responseBody.Length > 300 ? responseBody[..300] : responseBody)}";
            throw new HttpRequestException(
                $"Saving the estimate failed with {(int)response.StatusCode} {response.ReasonPhrase}{detail}",
                inner: null,
                statusCode: response.StatusCode);
        }

        if (response.Content.Headers.ContentType?.MediaType?.Contains("json", StringComparison.OrdinalIgnoreCase) != true)
            return null;

        try
        {
            var echoedOutcome = await response.Content.ReadFromJsonAsync<SessionOutcomeDto>(SerializerOptions, ct);
            return echoedOutcome is { Roles.Count: > 0 } ? echoedOutcome : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
