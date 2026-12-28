using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using ReziHub.Analytics.FSharp;
using ReziHub.Api.Common.Mediator;

namespace ReziHub.Api.Features.Statistics;

[ApiController]
[Route("api/sessions/{sessionId:int}")]
[Tags("Statistics")]
public sealed class StatisticsController(IMediator mediator) : ControllerBase
{
    /// <summary>
    /// Computes aggregate session and county statistics using the F# scoring engine. Responses are output-cached.
    /// </summary>
    /// <param name="sessionId">Exam session ID.</param>
    /// <param name="ct">Cancellation token.</param>
    [HttpGet("statistics")]
    [OutputCache(PolicyName = "StatisticsPolicy")]
    [ProducesResponseType(typeof(SessionStatistics), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SessionStatistics>> GetStatistics(
        int sessionId,
        CancellationToken ct = default)
    {
        var statistics = await mediator.SendAsync(new GetSessionStatisticsQuery(sessionId), ct);

        return statistics is null
            ? NotFound(new { error = $"Exam session {sessionId} was not found." })
            : Ok(statistics);
    }

    /// <summary>
    /// Evaluates admission chances for a candidate score against session openings using the F# scoring engine.
    /// </summary>
    /// <param name="sessionId">Exam session ID.</param>
    /// <param name="score">Candidate simple exam score (must be non-negative).</param>
    /// <param name="center">Optional case-insensitive training center filter.</param>
    /// <param name="ct">Cancellation token.</param>
    [HttpGet("chances")]
    [ProducesResponseType(typeof(IReadOnlyList<ChanceAssessment>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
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
