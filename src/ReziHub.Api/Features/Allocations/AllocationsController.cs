using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReziHub.Api.Common.Mediator;

namespace ReziHub.Api.Features.Allocations;

[ApiController]
[Route("api/allocations")]
public sealed class AllocationsController(IMediator mediator) : ControllerBase
{
    [HttpGet("{id:int}")]
    public async Task<ActionResult<AllocationDto>> GetById(int id, CancellationToken ct)
    {
        var allocation = await mediator.SendAsync(new GetAllocationByIdQuery(id), ct);
        return allocation is null
            ? NotFound(new { error = $"Allocation {id} was not found." })
            : Ok(allocation);
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AllocationDto>>> GetBySession(
        [FromQuery] int sessionId,
        CancellationToken ct)
    {
        var allocations = await mediator.SendAsync(new GetAllocationsBySessionQuery(sessionId), ct);
        return allocations is null
            ? NotFound(new { error = $"Exam session {sessionId} was not found." })
            : Ok(allocations);
    }

    [Authorize]
    [HttpPost]
    public async Task<ActionResult<AllocationDto>> Create(
        [FromBody] CreateAllocationRequest request,
        CancellationToken ct)
    {
        var command = new CreateAllocationCommand(request.ExamResultId, request.ResidencyOpeningId);
        var result = await mediator.SendAsync(command, ct);

        return result.Status switch
        {
            CreateAllocationStatus.Created => CreatedAtAction(
                nameof(GetById),
                new { id = result.Allocation!.Id },
                result.Allocation),
            CreateAllocationStatus.NotFound => NotFound(new { error = result.Error }),
            CreateAllocationStatus.Invalid => BadRequest(new { error = result.Error }),
            CreateAllocationStatus.Conflict => Conflict(new { error = result.Error }),
            _ => BadRequest()
        };
    }

    [Authorize]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var deleted = await mediator.SendAsync(new DeleteAllocationCommand(id), ct);
        return deleted
            ? NoContent()
            : NotFound(new { error = $"Allocation {id} was not found." });
    }
}
