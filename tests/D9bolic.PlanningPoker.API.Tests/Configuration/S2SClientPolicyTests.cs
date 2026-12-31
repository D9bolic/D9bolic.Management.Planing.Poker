using System.Security.Claims;
using AwesomeAssertions;
using D9bolic.PlanningPoker.API.Configuration;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace D9bolic.PlanningPoker.API.Tests.Configuration;

public class S2SClientPolicyTests
{
    private static readonly IReadOnlySet<string> AllowedClientIds =
        new HashSet<string>(StringComparer.Ordinal) { "scope-to-planningpoker" };

    private static ClaimsPrincipal Principal(bool authenticated, params (string Type, string Value)[] claims)
    {
        var identity = new ClaimsIdentity(
            claims.Select(c => new Claim(c.Type, c.Value)),
            authenticated ? "OpenIddict.Validation.AspNetCore" : null);
        return new ClaimsPrincipal(identity);
    }

    [Fact]
    public void IsAllowedClient_AllowListedServiceClient_ReturnsTrue()
    {
        // Arrange
        var user = Principal(true,
            ("sub", "scope-to-planningpoker"),
            ("client_id", "scope-to-planningpoker"),
            ("scope", "planningpoker.api"));

        // Act
        var allowed = S2SClientPolicy.IsAllowedClient(user, AllowedClientIds);

        // Assert
        allowed.Should().BeTrue();
    }

    [Theory]
    [InlineData("planningpoker.ui")]
    [InlineData("scope.ui")]
    public void IsAllowedClient_UserTokenWithPlanningPokerScope_ReturnsFalse(string uiClientId)
    {
        // Arrange
        var user = Principal(true,
            ("sub", "user-1"),
            ("client_id", uiClientId),
            ("scope", "openid profile planningpoker.api"),
            (ClaimTypes.Role, "Admin"));

        // Act
        var allowed = S2SClientPolicy.IsAllowedClient(user, AllowedClientIds);

        // Assert
        allowed.Should().BeFalse();
    }

    [Fact]
    public void IsAllowedClient_NoClientIdClaim_ReturnsFalse()
    {
        // Arrange
        var user = Principal(true, ("sub", "scope-to-planningpoker"), ("scope", "planningpoker.api"));

        // Act
        var allowed = S2SClientPolicy.IsAllowedClient(user, AllowedClientIds);

        // Assert
        allowed.Should().BeFalse();
    }

    [Fact]
    public void IsAllowedClient_UnauthenticatedIdentity_ReturnsFalse()
    {
        // Arrange
        var user = Principal(false, ("client_id", "scope-to-planningpoker"));

        // Act
        var allowed = S2SClientPolicy.IsAllowedClient(user, AllowedClientIds);

        // Assert
        allowed.Should().BeFalse();
    }

    [Fact]
    public void GetAllowedClientIds_KeyMissing_ReturnsDefault()
    {
        // Arrange
        var configuration = new ConfigurationBuilder().Build();

        // Act
        var clientIds = S2SClientPolicy.GetAllowedClientIds(configuration);

        // Assert
        clientIds.Should().BeEquivalentTo(["scope-to-planningpoker"]);
    }

    [Fact]
    public void GetAllowedClientIds_Configured_ReturnsConfiguredIdsOnly()
    {
        // Arrange
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string>
            {
                ["PlanningPoker:S2S:AllowedClientIds:0"] = "scope-to-planningpoker",
                ["PlanningPoker:S2S:AllowedClientIds:1"] = " other-service ",
                ["PlanningPoker:S2S:AllowedClientIds:2"] = "",
            })
            .Build();

        // Act
        var clientIds = S2SClientPolicy.GetAllowedClientIds(configuration);

        // Assert
        clientIds.Should().BeEquivalentTo(["scope-to-planningpoker", "other-service"]);
    }
}
