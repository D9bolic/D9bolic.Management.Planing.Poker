using D9bolic.Authorization;
using D9bolic.PlanningPoker.API.Business;
using D9bolic.PlanningPoker.API.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace D9bolic.PlanningPoker.API.Controllers;

/// <summary>
/// Persistence endpoints for sessions run on the voting hub (VM). The head UI reads the votes
/// with the hub's <c>GetSessionResult</c>, posts them here, and calls <c>EndSession</c> on success.
/// </summary>
[Authorize]
[Route("Estimations/Sessions")]
[ApiController]
public class EstimationSessionController : Controller
{
    private readonly ISessionCompletionService _sessionCompletionService;

    /// <summary>Creates the controller.</summary>
    public EstimationSessionController(ISessionCompletionService sessionCompletionService)
    {
        _sessionCompletionService = sessionCompletionService;
    }

    /// <summary>
    /// Admin/Lead: saves the per-role estimates of a finished session and broadcasts
    /// <c>EstimationCompleted</c>. Admins may complete any ticket; Leads only tickets they own
    /// (otherwise 403). Idempotent per ticket: re-posting replaces the estimates.
    /// </summary>
    /// <param name="ticketId">Local PP ticket id.</param>
    /// <param name="request">Votes from <c>GetSessionResult</c> plus optional per-role final values.</param>
    /// <param name="cancellationToken">Request cancellation.</param>
    [HttpPost("{ticketId:int}/Complete", Name = "CompleteEstimationSession")]
    [ProducesResponseType(typeof(CompletedSessionDto), 200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(403)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> Complete(
        int ticketId,
        [FromBody] CompleteSessionRequest request,
        CancellationToken cancellationToken)
    {
        if (!OwnershipGuard.IsAdminOrLead(User))
            return Forbid();

        if (ticketId <= 0 || request is null)
            return BadRequest();

        try
        {
            return Ok(await _sessionCompletionService.Complete(ticketId, request, User, cancellationToken));
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (ArgumentException ex)
        {
            return Problem(detail: ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
    }
}
