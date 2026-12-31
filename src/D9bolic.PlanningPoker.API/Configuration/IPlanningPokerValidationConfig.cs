using D9bolic.Generator.Configuration.Sources.Environment;

namespace D9bolic.PlanningPoker.API.Configuration;

/// <summary>
/// OpenIddict validation configuration for Planning Poker API.
/// Values are sourced from environment variables so secrets are never baked into appsettings.
/// </summary>
public interface IPlanningPokerValidationConfig
{
    /// <summary>Authority (issuer) URL of the OpenIddict server used for token introspection.</summary>
    [EnvironmentVariable("Identity.Authority")]
    string Authority { get; }

    /// <summary>Client ID registered in OpenIddict for planningpoker.api introspection.</summary>
    [EnvironmentVariable("PlanningPoker.Validation.ClientId")]
    string ClientId { get; }

    /// <summary>Client secret for the planningpoker.api introspection registration.</summary>
    [EnvironmentVariable("PlanningPoker.Validation.ClientSecret")]
    string ClientSecret { get; }
}
