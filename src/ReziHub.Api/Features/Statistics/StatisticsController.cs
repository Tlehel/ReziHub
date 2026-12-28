using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using ReziHub.Analytics.FSharp;
using ReziHub.Api.Common.Mediator;

namespace ReziHub.Api.Features.Statistics;

[ApiController]
[Route("api/sessions/{sessionId:int}")]
public sealed class StatisticsController(IMediator mediator) : ControllerBase
{
    [HttpGet("statistics")]
    [OutputCache(PolicyName = "StatisticsPolicy")]
    public async Task<ActionResult<SessionStatistics>> GetStatistics(
        int sessionId,
        CancellationToken ct = default)
    {
        var statistics = await mediator.SendAsync(new GetSessionStatisticsQuery(sessionId), ct);

        return statistics is null
            ? NotFound(new { error = $"Exam session {sessionId} was not found." })
            : Ok(statistics);
    }

    [HttpGet("chances")]
    public async Task<ActionResult<IReadOnlyList<ChanceAssessment>>> GetChances(
        int sessionId,
        [FromQuery] int score,
        [FromQuery] string? center = null,
        CancellationToken ct = default)
    {
        var result = await mediator.SendAsync(new GetAdmissionChancesQuery(sessionId, score, center), ct);

        return result.Status switch
        {
            GetAdmissionChancesStatus.Ok => Ok(result.Assessments),
            GetAdmissionChancesStatus.Invalid => BadRequest(new { error = result.Error }),
            GetAdmissionChancesStatus.SessionNotFound => NotFound(new { error = result.Error }),
            _ => BadRequest()
        };
    }
}
