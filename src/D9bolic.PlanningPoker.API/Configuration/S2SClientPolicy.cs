using System.Security.Claims;
using OpenIddict.Abstractions;

namespace D9bolic.PlanningPoker.API.Configuration;

/// <summary>
/// The <c>S2SOnly</c> authorization policy: admits only tokens issued to an allow-listed
/// service client. User tokens issued to <c>planningpoker.ui</c> or <c>scope.ui</c> also carry the
/// <c>planningpoker.api</c> scope, so a scope check alone would admit any signed-in user.
/// </summary>
public static class S2SClientPolicy
{
    /// <summary>Policy name used by <see cref="Hub.EstimationCompletedHub"/>.</summary>
    public const string PolicyName = "S2SOnly";

    /// <summary>Configuration key holding the allowed client ids (string array).</summary>
    public const string AllowedClientIdsConfigKey = "PlanningPoker:S2S:AllowedClientIds";

    /// <summary>Client ids admitted when <see cref="AllowedClientIdsConfigKey"/> is not configured.</summary>
    public static readonly IReadOnlyList<string> DefaultAllowedClientIds = ["scope-to-planningpoker"];

    /// <summary>
    /// Reads the allow-list from <paramref name="configuration"/>, falling back to
    /// <see cref="DefaultAllowedClientIds"/> when the key is missing or empty.
    /// </summary>
    public static IReadOnlySet<string> GetAllowedClientIds(IConfiguration configuration)
    {
        var configured = configuration.GetSection(AllowedClientIdsConfigKey).Get<string[]>()
            ?.Where(clientId => !string.IsNullOrWhiteSpace(clientId))
            .Select(clientId => clientId.Trim())
            .ToArray();

        return new HashSet<string>(
            configured is { Length: > 0 } ? configured : DefaultAllowedClientIds,
            StringComparer.Ordinal);
    }

    /// <summary>
    /// Returns <c>true</c> when <paramref name="user"/> is authenticated and its
    /// <c>client_id</c> claim (set by OpenIddict validation from the introspection response)
    /// is in <paramref name="allowedClientIds"/>.
    /// </summary>
    public static bool IsAllowedClient(ClaimsPrincipal user, IReadOnlySet<string> allowedClientIds)
    {
        if (user?.Identity?.IsAuthenticated != true)
            return false;

        return user.FindAll(OpenIddictConstants.Claims.ClientId)
            .Any(claim => allowedClientIds.Contains(claim.Value));
    }
}
