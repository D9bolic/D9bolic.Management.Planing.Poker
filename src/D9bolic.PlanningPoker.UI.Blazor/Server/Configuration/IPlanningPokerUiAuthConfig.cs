using D9bolic.Generator.Configuration.Sources.Environment;

namespace D9bolic.PlanningPoker.UI.Blazor.Server.Configuration;

public interface IPlanningPokerUiAuthConfig
{
    [EnvironmentVariable("Identity.Authority")] string Authority { get; }
    [EnvironmentVariable("Seed.PlanningPokerUi.Secret")] string ClientSecret { get; }
}
