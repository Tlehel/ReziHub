using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using ReziHub.Api.Common.Mediator;

namespace ReziHub.Api.Features.Results;

[ApiController]
[Route("api/sessions/{sessionId:int}/results")]
[Tags("Results")]
public sealed class ResultsController(IMediator mediator, IOutputCacheStore cacheStore) : ControllerBase
{
    /// <summary>
    /// Retrieves a keyset-paginated page of exam results ordered by position.
    /// </summary>
    /// <param name="sessionId">Exam session ID.</param>
    /// <param name="afterPosition">Optional cursor returning results strictly after this position.</param>
    /// <param name="pageSize">Number of items to return (1–200, default 50).</param>
    /// <param name="county">Optional county code filter.</param>
    /// <param name="minScore">Optional minimum simple score filter.</param>
    /// <param name="ct">Cancellation token.</param>
    [HttpGet]
    [ProducesResponseType(typeof(KeysetPageResponse<ExamResultDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<KeysetPageResponse<ExamResultDto>>> GetPage(
        int sessionId,
        [FromQuery] int? afterPosition,
        [FromQuery] int pageSize = 50,
        [FromQuery] string? county = null,
        [FromQuery] int? minScore = null,
        CancellationToken ct = default)
    {
        var result = await mediator.SendAsync(
            new GetResultsQuery(sessionId, afterPosition, pageSize, county, minScore),
            ct);

        return result.Status switch
        {
            GetResultsStatus.Ok => Ok(result.Page),
            GetResultsStatus.Invalid => BadRequest(new { error = result.Error }),
            GetResultsStatus.SessionNotFound => NotFound(new { error = result.Error }),
            _ => BadRequest()
        };
    }

    /// <summary>
    /// Retrieves detailed exam result information for a candidate, enriched with F# pass status, score band, and percentile.
    /// </summary>
    /// <param name="sessionId">Exam session ID.</param>
    /// <param name="competitionNumber">Candidate competition number within the session.</param>
    /// <param name="ct">Cancellation token.</param>
    [HttpGet("{competitionNumber:int}")]
    [ProducesResponseType(typeof(ExamResultDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ExamResultDetailDto>> GetByCompetitionNumber(
        int sessionId,
        int competitionNumber,
        CancellationToken ct = default)
    {
        var result = await mediator.SendAsync(
            new GetResultByCompetitionNumberQuery(sessionId, competitionNumber),
            ct);

        return result is null
            ? NotFound(new { error = $"Result for competition number {competitionNumber} in session {sessionId} was not found." })
            : Ok(result);
    }

    /// <summary>
    /// Imports candidate exam results from a CSV file and invalidates cached statistics when new rows are added. Requires a valid X-Api-Key header.
    /// </summary>
    /// <param name="sessionId">Exam session ID.</param>
    /// <param name="file">CSV file containing official exam results.</param>
    /// <param name="ct">Cancellation token.</param>
    [Authorize]
    [HttpPost("import")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(ImportResultsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ImportResultsResponse>> Import(
        int sessionId,
        IFormFile? file,
        CancellationToken ct = default)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequest(new { error = "A non-empty CSV file is required." });
        }

        await using var stream = file.OpenReadStream();
        var result = await mediator.SendAsync(new ImportResultsCommand(sessionId, stream), ct);

        if (result.Status == ImportResultsStatus.Ok && result.Response is { ImportedCount: > 0 })
        {
            await cacheStore.EvictByTagAsync("statistics", ct);
        }

        return result.Status switch
        {
            ImportResultsStatus.Ok => Ok(result.Response),
            ImportResultsStatus.Invalid => BadRequest(new { error = result.Error }),
            ImportResultsStatus.SessionNotFound => NotFound(new { error = result.Error }),
            _ => BadRequest()
        };
    }
}
