using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReziHub.Api.Common.Mediator;

namespace ReziHub.Api.Features.Allocations;

[ApiController]
[Route("api/allocations")]
[Tags("Allocations")]
public sealed class AllocationsController(IMediator mediator) : ControllerBase
{
    /// <summary>
    /// Retrieves a single spot allocation by its ID.
    /// </summary>
    /// <param name="id">Allocation ID.</param>
    /// <param name="ct">Cancellation token.</param>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(AllocationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AllocationDto>> GetById(int id, CancellationToken ct)
    {
        var allocation = await mediator.SendAsync(new GetAllocationByIdQuery(id), ct);
        return allocation is null
            ? NotFound(new { error = $"Allocation {id} was not found." })
            : Ok(allocation);
    }

    /// <summary>
    /// Lists all spot allocations for a given exam session ordered by candidate position.
    /// </summary>
    /// <param name="sessionId">Exam session ID.</param>
    /// <param name="ct">Cancellation token.</param>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<AllocationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<AllocationDto>>> GetBySession(
        [FromQuery] int sessionId,
        CancellationToken ct)
    {
        var allocations = await mediator.SendAsync(new GetAllocationsBySessionQuery(sessionId), ct);
        return allocations is null
            ? NotFound(new { error = $"Exam session {sessionId} was not found." })
            : Ok(allocations);
    }

    /// <summary>
    /// Allocates a residency opening slot to an eligible candidate inside an atomic transaction. Requires a valid X-Api-Key header.
    /// </summary>
    /// <param name="request">Candidate result ID and target opening ID.</param>
    /// <param name="ct">Cancellation token.</param>
    [Authorize]
    [HttpPost]
    [ProducesResponseType(typeof(AllocationDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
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

    /// <summary>
    /// Removes a spot allocation and restores the opening's remaining slot count atomically. Requires a valid X-Api-Key header.
    /// </summary>
    /// <param name="id">Allocation ID to delete.</param>
    /// <param name="ct">Cancellation token.</param>
    [Authorize]
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var deleted = await mediator.SendAsync(new DeleteAllocationCommand(id), ct);
        return deleted
            ? NoContent()
            : NotFound(new { error = $"Allocation {id} was not found." });
    }
}
