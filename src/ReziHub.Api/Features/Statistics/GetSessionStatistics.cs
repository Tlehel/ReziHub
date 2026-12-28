using Microsoft.EntityFrameworkCore;
using ReziHub.Analytics.FSharp;
using ReziHub.Api.Common.Mediator;
using ReziHub.Api.Infrastructure;

namespace ReziHub.Api.Features.Statistics;

public sealed record GetSessionStatisticsQuery(int ExamSessionId) : IQuery<SessionStatistics?>;

public sealed class GetSessionStatisticsHandler(AppDbContext db)
    : IRequestHandler<GetSessionStatisticsQuery, SessionStatistics?>
{
    public async Task<SessionStatistics?> HandleAsync(GetSessionStatisticsQuery request, CancellationToken ct)
    {
        var session = await db.ExamSessions
            .AsNoTracking()
            .Where(s => s.Id == request.ExamSessionId)
            .Select(s => new { s.Year, s.MaxScore })
            .FirstOrDefaultAsync(ct);

        if (session is null)
        {
            return null;
        }

        var samples = await db.ExamResults
            .AsNoTracking()
            .Where(r => r.ExamSessionId == request.ExamSessionId)
            .Select(r => new ResultSample(r.CountyCode, r.SimpleScore, r.WeightedScore))
            .ToArrayAsync(ct);

        return ScoringEngine.ComputeStatistics(session.Year, session.MaxScore, samples);
    }
}
