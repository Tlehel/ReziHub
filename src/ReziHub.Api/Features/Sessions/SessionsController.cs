using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReziHub.Api.Common.Mediator;

namespace ReziHub.Api.Features.Sessions;

[ApiController]
[Route("api/sessions")]
public sealed class SessionsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<SessionDto>>> GetAll(CancellationToken ct)
    {
        var sessions = await mediator.SendAsync(new GetSessionsQuery(), ct);
        return Ok(sessions);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<SessionDto>> GetById(int id, CancellationToken ct)
    {
        var session = await mediator.SendAsync(new GetSessionByIdQuery(id), ct);
        return session is null ? NotFound() : Ok(session);
    }

    [Authorize]
    [HttpPost]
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
