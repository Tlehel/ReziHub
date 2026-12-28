using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using ReziHub.Api.Common.Mediator;

namespace ReziHub.Api.Features.Results;

[ApiController]
[Route("api/sessions/{sessionId:int}/results")]
public sealed class ResultsController(IMediator mediator, IOutputCacheStore cacheStore) : ControllerBase
{
    [HttpGet]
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

    [HttpGet("{competitionNumber:int}")]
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

    [Authorize]
    [HttpPost("import")]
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
