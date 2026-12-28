using Microsoft.EntityFrameworkCore;
using ReziHub.Api.Common.Mediator;
using ReziHub.Api.Infrastructure;

namespace ReziHub.Api.Features.Allocations;

public sealed record GetAllocationByIdQuery(int Id) : IQuery<AllocationDto?>;

public sealed class GetAllocationByIdHandler(AppDbContext db)
    : IRequestHandler<GetAllocationByIdQuery, AllocationDto?>
{
    public Task<AllocationDto?> HandleAsync(GetAllocationByIdQuery request, CancellationToken ct) =>
        db.SpotAllocations
            .AsNoTracking()
            .Where(a => a.Id == request.Id)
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
            .FirstOrDefaultAsync(ct);
}
