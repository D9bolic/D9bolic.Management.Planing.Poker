using System.Security.Claims;
using AwesomeAssertions;
using D9bolic.PlanningPoker.API.Business;
using D9bolic.PlanningPoker.API.Controllers;
using D9bolic.PlanningPoker.API.Dtos;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Moq.AutoMock;
using Xunit;

namespace D9bolic.PlanningPoker.API.Tests.Controllers;

public class EstimationSessionControllerTests
{
    private readonly AutoMocker _mocker = new();

    private EstimationSessionController CreateSut(params string[] roles)
    {
        var sut = _mocker.CreateInstance<EstimationSessionController>();
        var identity = new ClaimsIdentity(
            roles.Select(role => new Claim(ClaimTypes.Role, role)).Append(new Claim("sub", "user-1")),
            "Test");
        sut.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) },
        };
        return sut;
    }

    private static CompleteSessionRequest Request() => new()
    {
        Votes = [new CompleteSessionVote { UserId = "u", DisplayName = "U", Role = "Dev", Value = "5" }],
    };

    [Fact]
    public async Task Complete_RegularUser_ReturnsForbidWithoutSaving()
    {
        // Arrange
        var sut = CreateSut();

        // Act
        var result = await sut.Complete(7, Request(), CancellationToken.None);

        // Assert
        result.Should().BeOfType<ForbidResult>();
        _mocker.GetMock<ISessionCompletionService>().Verify(
            s => s.Complete(It.IsAny<int>(), It.IsAny<CompleteSessionRequest>(), It.IsAny<ClaimsPrincipal>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Theory]
    [InlineData("Admin")]
    [InlineData("Lead")]
    public async Task Complete_AdminOrLead_ReturnsOkWithSavedResult(string role)
    {
        // Arrange
        var saved = new CompletedSessionDto { TicketId = 7 };
        _mocker.GetMock<ISessionCompletionService>()
            .Setup(s => s.Complete(7, It.IsAny<CompleteSessionRequest>(), It.IsAny<ClaimsPrincipal>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(saved);
        var sut = CreateSut(role);

        // Act
        var result = await sut.Complete(7, Request(), CancellationToken.None);

        // Assert
        result.Should().BeOfType<OkObjectResult>().Which.Value.Should().BeSameAs(saved);
    }

    [Fact]
    public async Task Complete_LeadOnForeignTicket_ReturnsForbid()
    {
        // Arrange
        _mocker.GetMock<ISessionCompletionService>()
            .Setup(s => s.Complete(7, It.IsAny<CompleteSessionRequest>(), It.IsAny<ClaimsPrincipal>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new UnauthorizedAccessException());
        var sut = CreateSut("Lead");

        // Act
        var result = await sut.Complete(7, Request(), CancellationToken.None);

        // Assert
        result.Should().BeOfType<ForbidResult>();
        _mocker.GetMock<ISessionCompletionService>().Verify(
            s => s.Complete(7, It.IsAny<CompleteSessionRequest>(),
                It.Is<ClaimsPrincipal>(p => p.FindFirst("sub")!.Value == "user-1"), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Complete_UnknownTicket_ReturnsNotFound()
    {
        // Arrange
        _mocker.GetMock<ISessionCompletionService>()
            .Setup(s => s.Complete(7, It.IsAny<CompleteSessionRequest>(), It.IsAny<ClaimsPrincipal>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new KeyNotFoundException());
        var sut = CreateSut("Admin");

        // Act
        var result = await sut.Complete(7, Request(), CancellationToken.None);

        // Assert
        result.Should().BeOfType<NotFoundResult>();
    }

    [Fact]
    public async Task Complete_NoUsableVotes_ReturnsBadRequest()
    {
        // Arrange
        _mocker.GetMock<ISessionCompletionService>()
            .Setup(s => s.Complete(7, It.IsAny<CompleteSessionRequest>(), It.IsAny<ClaimsPrincipal>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ArgumentException("no votes"));
        var sut = CreateSut("Admin");

        // Act
        var result = await sut.Complete(7, Request(), CancellationToken.None);

        // Assert
        result.Should().BeOfType<ObjectResult>()
            .Which.StatusCode.Should().Be(StatusCodes.Status400BadRequest);
    }
}
