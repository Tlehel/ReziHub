using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReziHub.Api.Common.Mediator;

namespace ReziHub.Api.Features.Sessions;

[ApiController]
[Route("api/sessions")]
[Tags("Sessions")]
public sealed class SessionsController(IMediator mediator) : ControllerBase
{
    /// <summary>
    /// Lists all residency exam sessions ordered by year descending.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<SessionDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<SessionDto>>> GetAll(CancellationToken ct)
    {
        var sessions = await mediator.SendAsync(new GetSessionsQuery(), ct);
        return Ok(sessions);
    }

    /// <summary>
    /// Retrieves a single residency exam session by its ID.
    /// </summary>
    /// <param name="id">Exam session ID.</param>
    /// <param name="ct">Cancellation token.</param>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(SessionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SessionDto>> GetById(int id, CancellationToken ct)
    {
        var session = await mediator.SendAsync(new GetSessionByIdQuery(id), ct);
        return session is null ? NotFound() : Ok(session);
    }

    /// <summary>
    /// Creates a new residency exam session. Requires a valid X-Api-Key header.
    /// </summary>
    /// <param name="request">Session details to create.</param>
    /// <param name="ct">Cancellation token.</param>
    [Authorize]
    [HttpPost]
    [ProducesResponseType(typeof(SessionDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SessionDto>> Create([FromBody] CreateSessionRequest request, CancellationToken ct)
    {
        var command = new CreateSessionCommand(request.Year, request.ExamDate, request.Domain, request.MaxScore);
        var result = await mediator.SendAsync(command, ct);

        return result.Status switch
        {
            CreateSessionStatus.Created => CreatedAtAction(
                nameof(GetById),
                new { id = result.Session!.Id },
                result.Session),
            CreateSessionStatus.Invalid => BadRequest(new { error = result.Error }),
            CreateSessionStatus.Conflict => Conflict(new { error = result.Error }),
            _ => BadRequest()
        };
    }
}
