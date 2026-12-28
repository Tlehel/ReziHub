using Microsoft.EntityFrameworkCore;
using ReziHub.Analytics.FSharp;
using ReziHub.Api.Common.Mediator;
using ReziHub.Api.Infrastructure;

namespace ReziHub.Api.Features.Results;

public sealed record GetResultByCompetitionNumberQuery(
    int ExamSessionId,
    int CompetitionNumber) : IQuery<ExamResultDetailDto?>;

public sealed class GetResultByCompetitionNumberHandler(AppDbContext db)
    : IRequestHandler<GetResultByCompetitionNumberQuery, ExamResultDetailDto?>
{
    public async Task<ExamResultDetailDto?> HandleAsync(GetResultByCompetitionNumberQuery request, CancellationToken ct)
    {
        var row = await db.ExamResults
            .AsNoTracking()
            .Where(r => r.ExamSessionId == request.ExamSessionId
                && r.CompetitionNumber == request.CompetitionNumber)
            .Select(r => new
            {
                r.Id,
                r.ExamSessionId,
                r.Position,
                r.CompetitionNumber,
                r.CountyCode,
                r.CandidateName,
                r.IsAnonymous,
                r.SimpleScore,
                r.WeightedScore,
                r.ExamSession.MaxScore
            })
            .FirstOrDefaultAsync(ct);

        if (row is null)
        {
            return null;
        }

        var allSimpleScores = await db.ExamResults
            .AsNoTracking()
            .Where(r => r.ExamSessionId == request.ExamSessionId)
            .Select(r => r.SimpleScore)
            .ToArrayAsync(ct);

        var threshold = ScoringEngine.PassingThreshold(row.MaxScore);
        var passed = row.SimpleScore >= threshold;
        var top10Cutoff = ScoringEngine.Top10Cutoff(allSimpleScores);
        var scoreBand = ScoringEngine.BandToString(
            ScoringEngine.ClassifyScore(row.MaxScore, top10Cutoff, row.SimpleScore));
        var percentile = ScoringEngine.CalculatePercentile(allSimpleScores, row.SimpleScore);

        return new ExamResultDetailDto(
            row.Id,
            row.ExamSessionId,
            row.Position,
            row.CompetitionNumber,
            row.CountyCode,
            row.CandidateName,
            row.IsAnonymous,
            row.SimpleScore,
            row.WeightedScore,
            passed,
            scoreBand,
            percentile);
    }
}
