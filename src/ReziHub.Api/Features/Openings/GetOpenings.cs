using Microsoft.EntityFrameworkCore;
using ReziHub.Api.Common.Mediator;
using ReziHub.Api.Infrastructure;

namespace ReziHub.Api.Features.Openings;

public sealed record GetOpeningsQuery(
    int ExamSessionId,
    string? TrainingCenter,
    string? OpeningType,
    bool OnlyAvailable = false) : IQuery<IReadOnlyList<OpeningDto>?>;

public sealed class GetOpeningsHandler(AppDbContext db)
    : IRequestHandler<GetOpeningsQuery, IReadOnlyList<OpeningDto>?>
{
    public async Task<IReadOnlyList<OpeningDto>?> HandleAsync(GetOpeningsQuery request, CancellationToken ct)
    {
        var sessionExists = await db.ExamSessions
            .AsNoTracking()
            .AnyAsync(s => s.Id == request.ExamSessionId, ct);

        if (!sessionExists)
        {
            return null;
        }

        var query = db.ResidencyOpenings
            .AsNoTracking()
            .Where(o => o.ExamSessionId == request.ExamSessionId);

        if (!string.IsNullOrWhiteSpace(request.TrainingCenter))
        {
            var center = request.TrainingCenter.Trim().ToLower();
            query = query.Where(o => o.TrainingCenter.ToLower().Contains(center));
        }

        if (!string.IsNullOrWhiteSpace(request.OpeningType))
        {
            var type = request.OpeningType.Trim().ToLower();
            query = query.Where(o => o.OpeningType.ToLower() == type);
        }

        if (request.OnlyAvailable)
        {
            query = query.Where(o => o.RemainingSlots > 0);
        }

        return await query
            .OrderBy(o => o.SpecialtyName)
            .ThenBy(o => o.TrainingCenter)
            .Select(o => new OpeningDto(
                o.Id,
                o.ExamSessionId,
                o.SpecialtyName,
                o.TrainingCenter,
                o.OpeningType,
                o.TotalSlots,
                o.RemainingSlots))
            .ToListAsync(ct);
    }
}
