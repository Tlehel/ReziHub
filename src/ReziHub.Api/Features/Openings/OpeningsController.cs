using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReziHub.Api.Common.Mediator;

namespace ReziHub.Api.Features.Openings;

[ApiController]
[Route("api/sessions/{sessionId:int}/openings")]
[Tags("Openings")]
public sealed class OpeningsController(IMediator mediator) : ControllerBase
{
    /// <summary>
    /// Lists residency openings for a session with optional filtering by center, type, and availability.
    /// </summary>
    /// <param name="sessionId">Exam session ID.</param>
    /// <param name="trainingCenter">Optional case-insensitive training center filter.</param>
    /// <param name="openingType">Optional opening type filter ("Loc" or "Post").</param>
    /// <param name="onlyAvailable">When true, returns only openings with remaining slots.</param>
    /// <param name="ct">Cancellation token.</param>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<OpeningDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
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

    /// <summary>
    /// Creates a new residency opening under the specified exam session. Requires a valid X-Api-Key header.
    /// </summary>
    /// <param name="sessionId">Exam session ID.</param>
    /// <param name="request">Opening details to create.</param>
    /// <param name="ct">Cancellation token.</param>
    [Authorize]
    [HttpPost]
    [ProducesResponseType(typeof(OpeningDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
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
