using Microsoft.EntityFrameworkCore;
using ReziHub.Api.Common.Mediator;
using ReziHub.Api.Infrastructure;

namespace ReziHub.Api.Features.Allocations;

public sealed record GetAllocationsBySessionQuery(int ExamSessionId) : IQuery<IReadOnlyList<AllocationDto>?>;

public sealed class GetAllocationsBySessionHandler(AppDbContext db)
    : IRequestHandler<GetAllocationsBySessionQuery, IReadOnlyList<AllocationDto>?>
{
    public async Task<IReadOnlyList<AllocationDto>?> HandleAsync(
        GetAllocationsBySessionQuery request,
        CancellationToken ct)
    {
        var sessionExists = await db.ExamSessions
            .AsNoTracking()
            .AnyAsync(s => s.Id == request.ExamSessionId, ct);

        if (!sessionExists)
        {
            return null;
        }

        return await db.SpotAllocations
            .AsNoTracking()
            .Where(a => a.ExamResult.ExamSessionId == request.ExamSessionId)
            .OrderBy(a => a.ExamResult.Position)
            .Select(a => new AllocationDto(
                a.Id,
                a.ExamResultId,
                a.ExamResult.ExamSessionId,
                a.ExamResult.Position,
                a.ExamResult.CompetitionNumber,
                a.ExamResult.CandidateName,
                a.ExamResult.SimpleScore,
                a.ResidencyOpeningId,
                a.ResidencyOpening.SpecialtyName,
                a.ResidencyOpening.TrainingCenter,
                a.ResidencyOpening.OpeningType,
                a.AllocatedAt))
            .ToListAsync(ct);
    }
}
