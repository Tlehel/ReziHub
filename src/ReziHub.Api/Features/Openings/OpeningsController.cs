using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReziHub.Api.Common.Mediator;

namespace ReziHub.Api.Features.Openings;

[ApiController]
[Route("api/sessions/{sessionId:int}/openings")]
public sealed class OpeningsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<OpeningDto>>> GetAll(
        int sessionId,
        [FromQuery] string? trainingCenter,
        [FromQuery] string? openingType,
        [FromQuery] bool onlyAvailable = false,
        CancellationToken ct = default)
    {
        var openings = await mediator.SendAsync(
            new GetOpeningsQuery(sessionId, trainingCenter, openingType, onlyAvailable),
            ct);

        return openings is null
            ? NotFound(new { error = $"Exam session {sessionId} was not found." })
            : Ok(openings);
    }

    [Authorize]
    [HttpPost]
    public async Task<ActionResult<OpeningDto>> Create(
        int sessionId,
        [FromBody] CreateOpeningRequest request,
        CancellationToken ct)
    {
        var command = new CreateOpeningCommand(
            sessionId,
            request.SpecialtyName,
            request.TrainingCenter,
            request.OpeningType,
            request.TotalSlots);

        var result = await mediator.SendAsync(command, ct);

        return result.Status switch
        {
            CreateOpeningStatus.Created => CreatedAtAction(
                nameof(GetAll),
                new { sessionId },
                result.Opening),
            CreateOpeningStatus.Invalid => BadRequest(new { error = result.Error }),
            CreateOpeningStatus.SessionNotFound => NotFound(new { error = result.Error }),
            _ => BadRequest()
        };
    }
}
