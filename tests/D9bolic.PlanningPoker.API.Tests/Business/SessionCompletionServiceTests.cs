using System.Security.Claims;
using AwesomeAssertions;
using D9bolic.Authorization;
using D9bolic.PlanningPoker.API.Business;
using D9bolic.PlanningPoker.API.Dtos;
using D9bolic.PlanningPoker.API.Entities;
using D9bolic.PlanningPoker.API.Hub;
using D9bolic.PlanningPoker.API.Hub.Dtos;
using Microsoft.AspNetCore.SignalR;
using Moq;
using Moq.AutoMock;
using Xunit;

namespace D9bolic.PlanningPoker.API.Tests.Business;

public class SessionCompletionServiceTests
{
    private const int TicketId = 42;

    private readonly AutoMocker _mocker = new();
    private readonly Mock<IClientProxy> _allClients = new();
    private readonly List<object[]> _broadcasts = new();
    private readonly List<List<TicketEstimation>> _savedEstimationSets = new();
    private readonly Ticket _ticket = new()
    {
        Id = TicketId,
        JiraTicketId = "10042",
        JiraTicketKey = "PROJ-42",
        EstimationType = EstimationType.Fibonacci,
        OwnerSubjectId = "owner-1",
    };

    private static readonly ClaimsPrincipal AdminCaller = Caller("admin-1", "Admin");

    public SessionCompletionServiceTests()
    {
        var hubClients = new Mock<IHubClients>();
        hubClients.Setup(c => c.All).Returns(_allClients.Object);
        _mocker.GetMock<IHubContext<EstimationCompletedHub>>()
            .Setup(h => h.Clients).Returns(hubClients.Object);

        _allClients
            .Setup(c => c.SendCoreAsync(SessionCompletionService.EstimationCompletedEvent, It.IsAny<object[]>(), It.IsAny<CancellationToken>()))
            .Callback<string, object[], CancellationToken>((_, args, _) => _broadcasts.Add(args))
            .Returns(Task.CompletedTask);

        _mocker.GetMock<ITicketService>()
            .Setup(s => s.GetAll())
            .ReturnsAsync(() => new[] { _ticket });

        _mocker.GetMock<ITicketEstimationService>()
            .Setup(s => s.SaveEstimations(TicketId, It.IsAny<IEnumerable<TicketEstimation>>()))
            .Callback<int, IEnumerable<TicketEstimation>>((_, rows) => _savedEstimationSets.Add(rows.ToList()))
            .Returns(Task.CompletedTask);

        _mocker.GetMock<ITShirtSizeService>()
            .Setup(s => s.GetAll())
            .ReturnsAsync(new[]
            {
                new TShirtSize { Name = "M", JiraStoryPoints = 5, MinJiraStoryPoints = 3, MaxJiraStoryPoints = 8 },
                new TShirtSize { Name = "L", JiraStoryPoints = 13, MinJiraStoryPoints = 8, MaxJiraStoryPoints = 21 },
            });
    }

    private static ClaimsPrincipal Caller(string subjectId, params string[] roles) => new(new ClaimsIdentity(
        roles.Select(role => new Claim(ClaimTypes.Role, role)).Append(new Claim("sub", subjectId)),
        "Test"));

    private SessionCompletionService CreateSut() => _mocker.CreateInstance<SessionCompletionService>();

    private static CompleteSessionVote Vote(string role, string value, string userId = null) => new()
    {
        UserId = userId ?? Guid.NewGuid().ToString(),
        DisplayName = "Voter",
        Role = role,
        Value = value,
    };

    private EstimationCompletedPayload SingleBroadcastPayload()
    {
        _broadcasts.Should().ContainSingle();
        return _broadcasts[0].Should().ContainSingle().Subject.Should().BeOfType<EstimationCompletedPayload>().Subject;
    }

    [Fact]
    public async Task Complete_FibonacciVotes_SavesModePerRoleAndBroadcastsMeanRoundedValue()
    {
        // Arrange
        var sut = CreateSut();
        var request = new CompleteSessionRequest
        {
            EstimationType = EstimationType.Fibonacci,
            Votes = [Vote("Dev", "2"), Vote("Dev", "8"), Vote("QA", "3"), Vote("QA", "3"), Vote("QA", "5")],
        };

        // Act
        var result = await sut.Complete(TicketId, request, AdminCaller);

        // Assert
        _savedEstimationSets.Should().ContainSingle();
        _savedEstimationSets[0].Select(r => (r.Role, r.Value, r.MinPoints, r.MaxPoints)).Should().Equal(
            (TeamRole.Dev, "2", (int?)null, (int?)null),
            (TeamRole.QA, "3", null, null));
        _mocker.GetMock<ITicketService>().Verify(s => s.SaveEstimation(TicketId, "2"), Times.Once);
        _mocker.GetMock<ITicketService>().Verify(s => s.Update(It.IsAny<Ticket>()), Times.Never);

        var payload = SingleBroadcastPayload();
        payload.JiraTicketId.Should().Be("PROJ-42");
        payload.Roles.Should().ContainEquivalentOf(new EstimationCompletedRoleResult(
            TeamRole.Dev, EstimationType.Fibonacci, "5", StoryPoints: 5, Min: 2, Max: 8));
        payload.Roles.Should().ContainEquivalentOf(new EstimationCompletedRoleResult(
            TeamRole.QA, EstimationType.Fibonacci, "3", StoryPoints: 3, Min: 3, Max: 5));

        result.TicketId.Should().Be(TicketId);
        result.EstimationType.Should().Be(EstimationType.Fibonacci);
        result.Roles.Select(r => (r.Role, r.Value)).Should().Equal(("Dev", "2"), ("QA", "3"));
    }

    [Fact]
    public async Task Complete_TShirtVotes_SavesSizeBoundsAndPersistsChangedEstimationType()
    {
        // Arrange
        var sut = CreateSut();
        var request = new CompleteSessionRequest
        {
            EstimationType = EstimationType.TShirt,
            Votes = [Vote("Dev", "M"), Vote("Dev", "M"), Vote("Dev", "L")],
        };

        // Act
        var result = await sut.Complete(TicketId, request, AdminCaller);

        // Assert
        _savedEstimationSets.Should().ContainSingle().Which.Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new
            {
                TicketId,
                Role = (TeamRole?)TeamRole.Dev,
                EstimationType = EstimationType.TShirt,
                Value = "M",
                MinPoints = (int?)3,
                MaxPoints = (int?)8,
            });
        _mocker.GetMock<ITicketService>().Verify(
            s => s.Update(It.Is<Ticket>(t => t.Id == TicketId && t.EstimationType == EstimationType.TShirt)),
            Times.Once);

        SingleBroadcastPayload().Roles.Should().ContainSingle().Which.Should().Be(new EstimationCompletedRoleResult(
            TeamRole.Dev, EstimationType.TShirt, "M", StoryPoints: 5, Min: 3, Max: 8));

        result.Roles.Should().ContainSingle().Which.Should().BeEquivalentTo(new CompletedRoleEstimateDto
        {
            Role = "Dev",
            EstimationType = EstimationType.TShirt,
            Value = "M",
            MinPoints = 3,
            MaxPoints = 8,
        });
    }

    [Fact]
    public async Task Complete_FinalValueGiven_OverridesMajorityAndAddsRoleWithoutVotes()
    {
        // Arrange
        var sut = CreateSut();
        var request = new CompleteSessionRequest
        {
            EstimationType = EstimationType.Fibonacci,
            Votes = [Vote("Dev", "3"), Vote("Dev", "3"), Vote("Dev", "5")],
            FinalValues =
            [
                new CompleteSessionRoleValue { Role = "Dev", Value = "8" },
                new CompleteSessionRoleValue { Role = "QA", Value = "2" },
            ],
        };

        // Act
        var result = await sut.Complete(TicketId, request, AdminCaller);

        // Assert
        _savedEstimationSets.Should().ContainSingle()
            .Which.Select(r => (r.Role, r.Value)).Should().Equal((TeamRole.Dev, "8"), (TeamRole.QA, "2"));

        var payload = SingleBroadcastPayload();
        payload.Roles.Should().ContainEquivalentOf(new EstimationCompletedRoleResult(
            TeamRole.Dev, EstimationType.Fibonacci, "8", StoryPoints: 8, Min: 3, Max: 5));
        payload.Roles.Should().ContainEquivalentOf(new EstimationCompletedRoleResult(
            TeamRole.QA, EstimationType.Fibonacci, "2", StoryPoints: 2, Min: 2, Max: 2));

        result.Roles.Select(r => r.Value).Should().Equal("8", "2");
    }

    [Fact]
    public async Task Complete_ZeroEmptyAndUnknownRoleVotes_AreIgnored()
    {
        // Arrange
        var sut = CreateSut();
        var request = new CompleteSessionRequest
        {
            EstimationType = EstimationType.Fibonacci,
            Votes = [Vote("Dev", "0"), Vote("Dev", ""), Vote("Manager", "13"), Vote(null, "13"), Vote("1", "5")],
        };

        // Act
        var result = await sut.Complete(TicketId, request, AdminCaller);

        // Assert
        _savedEstimationSets.Should().ContainSingle()
            .Which.Should().ContainSingle()
            .Which.Should().Match<TicketEstimation>(r => r.Role == TeamRole.Dev && r.Value == "5");
        result.Roles.Should().ContainSingle().Which.Role.Should().Be("Dev");
    }

    [Fact]
    public async Task Complete_NoUsableVotes_ThrowsArgumentExceptionWithoutSaving()
    {
        // Arrange
        var sut = CreateSut();
        var request = new CompleteSessionRequest { Votes = [Vote("Dev", "0")] };

        // Act
        var act = () => sut.Complete(TicketId, request, AdminCaller);

        // Assert
        await act.Should().ThrowAsync<ArgumentException>();
        _savedEstimationSets.Should().BeEmpty();
        _broadcasts.Should().BeEmpty();
    }

    [Fact]
    public async Task Complete_UnknownTicket_ThrowsKeyNotFoundWithoutSaving()
    {
        // Arrange
        var sut = CreateSut();
        var request = new CompleteSessionRequest { Votes = [Vote("Dev", "3")] };

        // Act
        var act = () => sut.Complete(TicketId + 1, request, AdminCaller);

        // Assert
        await act.Should().ThrowAsync<KeyNotFoundException>();
        _mocker.GetMock<ITicketEstimationService>().Verify(
            s => s.SaveEstimations(It.IsAny<int>(), It.IsAny<IEnumerable<TicketEstimation>>()), Times.Never);
        _broadcasts.Should().BeEmpty();
    }

    [Fact]
    public async Task Complete_RepeatedForSameTicket_ReplacesEstimationsWithSameRows()
    {
        // Arrange
        var sut = CreateSut();
        var request = new CompleteSessionRequest { Votes = [Vote("Dev", "5"), Vote("QA", "3")] };

        // Act
        var first = await sut.Complete(TicketId, request, AdminCaller);
        var second = await sut.Complete(TicketId, request, AdminCaller);

        // Assert
        _savedEstimationSets.Should().HaveCount(2);
        _savedEstimationSets[1].Should().BeEquivalentTo(_savedEstimationSets[0]);
        second.Should().BeEquivalentTo(first);
    }

    [Fact]
    public async Task Complete_BroadcastFails_StillReturnsSavedResult()
    {
        // Arrange
        _allClients
            .Setup(c => c.SendCoreAsync(It.IsAny<string>(), It.IsAny<object[]>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("hub down"));
        var sut = CreateSut();
        var request = new CompleteSessionRequest { Votes = [Vote("Dev", "5")] };

        // Act
        var result = await sut.Complete(TicketId, request, AdminCaller);

        // Assert
        result.Roles.Should().ContainSingle().Which.Value.Should().Be("5");
        _savedEstimationSets.Should().ContainSingle();
    }

    [Fact]
    public async Task Complete_LeadOnForeignTicket_ThrowsUnauthorizedWithoutSaving()
    {
        // Arrange
        var sut = CreateSut();
        var request = new CompleteSessionRequest { Votes = [Vote("Dev", "3")] };

        // Act
        var act = () => sut.Complete(TicketId, request, Caller("lead-2", "Lead"));

        // Assert
        await act.Should().ThrowAsync<UnauthorizedAccessException>();
        _mocker.GetMock<ITicketEstimationService>().Verify(
            s => s.SaveEstimations(It.IsAny<int>(), It.IsAny<IEnumerable<TicketEstimation>>()), Times.Never);
        _mocker.GetMock<ITicketService>().Verify(s => s.SaveEstimation(It.IsAny<int>(), It.IsAny<string>()), Times.Never);
        _broadcasts.Should().BeEmpty();
    }

    [Fact]
    public async Task Complete_LeadOnOwnTicket_SavesEstimations()
    {
        // Arrange
        var sut = CreateSut();
        var request = new CompleteSessionRequest { Votes = [Vote("Dev", "3")] };

        // Act
        var result = await sut.Complete(TicketId, request, Caller("owner-1", "Lead"));

        // Assert
        result.Roles.Should().ContainSingle().Which.Value.Should().Be("3");
        _savedEstimationSets.Should().ContainSingle();
    }

    [Fact]
    public async Task Complete_LeadOnTicketWithoutOwner_ThrowsUnauthorized()
    {
        // Arrange
        _ticket.OwnerSubjectId = null;
        var sut = CreateSut();
        var request = new CompleteSessionRequest { Votes = [Vote("Dev", "3")] };

        // Act
        var act = () => sut.Complete(TicketId, request, Caller("owner-1", "Lead"));

        // Assert
        await act.Should().ThrowAsync<UnauthorizedAccessException>();
        _savedEstimationSets.Should().BeEmpty();
    }

    [Theory]
    [InlineData(new[] { "5", "3", "5" }, EstimationType.Fibonacci, "5")]
    [InlineData(new[] { "8", "3" }, EstimationType.Fibonacci, "3")]
    [InlineData(new[] { "M", "L" }, EstimationType.TShirt, "L")]
    public void PickMode_Votes_ReturnsModeWithLowestTieBreak(string[] votes, EstimationType estimationType, string expected)
    {
        // Act
        var mode = SessionCompletionService.PickMode(votes, estimationType);

        // Assert
        mode.Should().Be(expected);
    }
}
