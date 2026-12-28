using Microsoft.EntityFrameworkCore;
using ReziHub.Api.Common.Mediator;
using ReziHub.Api.Infrastructure;

namespace ReziHub.Api.Features.Results;

public sealed record GetResultByCompetitionNumberQuery(
    int ExamSessionId,
    int CompetitionNumber) : IQuery<ExamResultDto?>;

public sealed class GetResultByCompetitionNumberHandler(AppDbContext db)
    : IRequestHandler<GetResultByCompetitionNumberQuery, ExamResultDto?>
{
    public async Task<ExamResultDto?> HandleAsync(GetResultByCompetitionNumberQuery request, CancellationToken ct)
    {
        return await db.ExamResults
            .AsNoTracking()
            .Where(r => r.ExamSessionId == request.ExamSessionId
                && r.CompetitionNumber == request.CompetitionNumber)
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
            .FirstOrDefaultAsync(ct);
    }
}
