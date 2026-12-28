using Microsoft.EntityFrameworkCore;
using ReziHub.Api.Common.Mediator;
using ReziHub.Api.Infrastructure;

namespace ReziHub.Api.Features.Results;

public sealed record GetResultsQuery(
    int ExamSessionId,
    int? AfterPosition,
    int PageSize = 50,
    string? County = null,
    int? MinScore = null) : IQuery<GetResultsResult>;

public enum GetResultsStatus
{
    Ok,
    Invalid,
    SessionNotFound
}

public sealed record GetResultsResult(
    GetResultsStatus Status,
    KeysetPageResponse<ExamResultDto>? Page = null,
    string? Error = null);

public sealed class GetResultsHandler(AppDbContext db)
    : IRequestHandler<GetResultsQuery, GetResultsResult>
{
    private const int MinPageSize = 1;
    private const int MaxPageSize = 200;

    public async Task<GetResultsResult> HandleAsync(GetResultsQuery request, CancellationToken ct)
    {
        if (request.PageSize is < MinPageSize or > MaxPageSize)
        {
            return new GetResultsResult(
                GetResultsStatus.Invalid,
                Error: $"PageSize must be between {MinPageSize} and {MaxPageSize}.");
        }

        var sessionExists = await db.ExamSessions
            .AsNoTracking()
            .AnyAsync(s => s.Id == request.ExamSessionId, ct);

        if (!sessionExists)
        {
            return new GetResultsResult(
                GetResultsStatus.SessionNotFound,
                Error: $"Exam session {request.ExamSessionId} was not found.");
        }

        var query = db.ExamResults
            .AsNoTracking()
            .Where(r => r.ExamSessionId == request.ExamSessionId);

        if (!string.IsNullOrWhiteSpace(request.County))
        {
            var county = request.County.Trim().ToUpperInvariant();
            query = query.Where(r => r.CountyCode == county);
        }

        if (request.MinScore.HasValue)
        {
            query = query.Where(r => r.SimpleScore >= request.MinScore.Value);
        }

        if (request.AfterPosition.HasValue)
        {
            query = query.Where(r => r.Position > request.AfterPosition.Value);
        }

        // True keyset pagination: uses (ExamSessionId, Position) composite index without OFFSET.
        // Fetch pageSize + 1 rows to determine HasMore without an extra COUNT(*) query.
        var rows = await query
            .OrderBy(r => r.Position)
            .Take(request.PageSize + 1)
            .Select(r => new ExamResultDto(
                r.Id,
                r.ExamSessionId,
                r.Position,
                r.CompetitionNumber,
                r.CountyCode,
                r.CandidateName,
                r.IsAnonymous,
                r.SimpleScore,
                r.WeightedScore))
            .ToListAsync(ct);

        var hasMore = rows.Count > request.PageSize;
        if (hasMore)
        {
            rows.RemoveAt(rows.Count - 1);
        }

        int? nextAfterPosition = hasMore ? rows[^1].Position : null;
        var page = new KeysetPageResponse<ExamResultDto>(rows, request.PageSize, nextAfterPosition, hasMore);

        return new GetResultsResult(GetResultsStatus.Ok, Page: page);
    }
}
