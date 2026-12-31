using D9bolic.Authorization;
using D9bolic.PlanningPoker.API.Business;
using D9bolic.PlanningPoker.API.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace D9bolic.PlanningPoker.API.Controllers;

[Authorize]
[Route("TShirtSizes")]
[ApiController]
public class TShirtSizeController : Controller
{
    private readonly ITShirtSizeService _service;

    public TShirtSizeController(ITShirtSizeService service)
    {
        _service = service;
    }

    [HttpGet(Name = "GetTShirtSizes")]
    [ProducesResponseType(typeof(IEnumerable<TShirtSize>), 200)]
    public async Task<IActionResult> Get()
    {
        return Ok(await _service.GetAll());
    }

    [HttpGet("{id:int}", Name = "GetTShirtSizeById")]
    [ProducesResponseType(typeof(TShirtSize), 200)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> Get(int id)
    {
        var size = await _service.GetById(id);

        if (size is null)
            return NotFound();

        return Ok(size);
    }

    [HttpPost(Name = "CreateTShirtSize")]
    [ProducesResponseType(typeof(int), 200)]
    public async Task<IActionResult> Post([FromBody] TShirtSize entity)
    {
        if (!OwnershipGuard.IsAdmin(User))
            return Forbid();

        return Ok(await _service.Create(entity));
    }

    [HttpPut(Name = "UpdateTShirtSize")]
    public async Task<IActionResult> Put([FromBody] TShirtSize entity)
    {
        if (!OwnershipGuard.IsAdmin(User))
            return Forbid();

        await _service.Update(entity);
        return Ok();
    }

    [HttpDelete("{id:int}", Name = "DeleteTShirtSize")]
    public async Task<IActionResult> Delete(int id)
    {
        if (!OwnershipGuard.IsAdmin(User))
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
}
