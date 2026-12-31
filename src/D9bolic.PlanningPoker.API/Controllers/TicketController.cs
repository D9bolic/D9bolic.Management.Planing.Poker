using D9bolic.Authorization;
using D9bolic.PlanningPoker.API.Business;
using D9bolic.PlanningPoker.API.Dtos;
using D9bolic.PlanningPoker.API.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace D9bolic.PlanningPoker.API.Controllers;

[Authorize]
[Route("Tickets")]
[ApiController]
public class TicketController : Controller
{
    private readonly ITicketService _service;
    private readonly ITicketEstimationService _estimationService;

    public TicketController(
        ITicketService service,
        ITicketEstimationService estimationService)
    {
        _service = service;
        _estimationService = estimationService;
    }

    [HttpGet(Name = "GetTickets")]
    [ProducesResponseType(typeof(IEnumerable<Ticket>), 200)]
    public async Task<IActionResult> Get()
    {
        return Ok(await _service.GetAll());
    }

    [HttpGet("Unestimated", Name = "GetUnestimatedTickets")]
    [ProducesResponseType(typeof(IEnumerable<Ticket>), 200)]
    public async Task<IActionResult> GetUnestimated()
    {
        return Ok(await _service.GetUnestimated());
    }

    /// <summary>
    /// Returns unestimated tickets owned by the currently authenticated end-user
    /// (identified by the OpenIddict <c>sub</c> claim). Tickets with no owner are
    /// excluded. This is the per-user queue for the PP UI initial load.
    /// </summary>
    [HttpGet("Unestimated/Mine", Name = "GetMyUnestimated")]
    [ProducesResponseType(typeof(IEnumerable<Ticket>), 200)]
    [ProducesResponseType(401)]
    public async Task<IActionResult> GetMyUnestimated()
    {
        var sub = OwnershipGuard.GetCurrentUserId(User);

        if (string.IsNullOrEmpty(sub))
            return Unauthorized();

        return Ok(await _service.GetUnestimatedForUser(sub));
    }

    /// <summary>
    /// Returns tickets that have at least one non-zero estimation row, joined with
    /// their estimation rows. Consumed by the Scope.API pull job which then writes
    /// the estimations back to Jira + Scope DB and deletes the ticket from PP.
    /// </summary>
    [HttpGet("Estimated", Name = "GetEstimatedTickets")]
    [ProducesResponseType(typeof(IEnumerable<EstimatedTicketDto>), 200)]
    public async Task<IActionResult> GetEstimated()
    {
        return Ok(await _service.GetEstimated());
    }

    [HttpGet("{jiraTicketId}/Estimation", Name = "GetTicketEstimation")]
    [ProducesResponseType(typeof(string), 200)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> GetEstimation(string jiraTicketId)
    {
        var ticket = await _service.GetByJiraId(jiraTicketId);

        if (ticket is null || ticket.Estimation is null)
            return NotFound();

        return Ok(ticket.Estimation);
    }

    [HttpPost(Name = "CreateTicket")]
    [ProducesResponseType(typeof(int), 200)]
    public async Task<IActionResult> Post([FromBody] Ticket entity)
    {
        // Allow both human admins and S2S service accounts (e.g. scope-to-planningpoker).
        if (!OwnershipGuard.IsAdminOrService(User))
            return Forbid();

        return Ok(await _service.Create(entity));
    }

    [HttpPut(Name = "UpdateTicket")]
    public async Task<IActionResult> Put([FromBody] Ticket entity)
    {
        if (!OwnershipGuard.IsAdmin(User))
            return Forbid();

        await _service.Update(entity);
        return Ok();
    }

    [HttpDelete("{id:int}", Name = "DeleteTicket")]
    [ProducesResponseType(200)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> Delete(int id)
    {
        if (!OwnershipGuard.IsAdminOrService(User))
            return Forbid();

        try
        {
            await _service.Delete(id);
            return Ok();
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    // ── Per-ticket estimation sub-resource ───────────────────────────────────

    /// <summary>
    /// Returns all per-role estimation rows for the given ticket.
    /// </summary>
    [HttpGet("{id:int}/Estimations", Name = "GetTicketEstimations")]
    [ProducesResponseType(typeof(IEnumerable<TicketEstimation>), 200)]
    public async Task<IActionResult> GetEstimations(int id)
    {
        return Ok(await _estimationService.GetByTicket(id));
    }

    /// <summary>
    /// Upserts the Role=null "Jira-estimated" marker row for the ticket.
    /// Called by the Scope job after it reads an estimation from Jira.
    /// Requires admin or S2S (any authenticated caller for now; tighten with scope
    /// claim when S2S clients are onboarded).
    /// </summary>
    [HttpPost("{id:int}/Estimations/MarkEstimated", Name = "MarkTicketEstimated")]
    [ProducesResponseType(200)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> MarkEstimated(int id, [FromBody] MarkEstimatedRequest request)
    {
        // Allow both human admins and S2S service accounts (e.g. scope-to-planningpoker).
        if (!OwnershipGuard.IsAdminOrService(User))
            return Forbid();

        try
        {
            await _estimationService.UpsertJiraEstimated(id, request.Value);
            return Ok();
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    /// <summary>
    /// Deletes all estimation rows for the ticket.
    /// Called by the Scope job when Jira loses its estimation.
    /// </summary>
    [HttpDelete("{id:int}/Estimations", Name = "DeleteTicketEstimations")]
    [ProducesResponseType(200)]
    public async Task<IActionResult> DeleteEstimations(int id)
    {
        // Allow both human admins and S2S service accounts (e.g. scope-to-planningpoker).
        if (!OwnershipGuard.IsAdminOrService(User))
            return Forbid();

        await _estimationService.DeleteByTicket(id);
        return Ok();
    }
}

/// <summary>Request body for <c>POST /Tickets/{id}/Estimations/MarkEstimated</c>.</summary>
public sealed record MarkEstimatedRequest(string Value);
