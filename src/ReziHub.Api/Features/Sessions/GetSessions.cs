using Microsoft.EntityFrameworkCore;
using ReziHub.Api.Common.Mediator;
using ReziHub.Api.Infrastructure;

namespace ReziHub.Api.Features.Sessions;

public sealed record GetSessionsQuery : IQuery<IReadOnlyList<SessionDto>>;

public sealed class GetSessionsHandler(AppDbContext db)
    : IRequestHandler<GetSessionsQuery, IReadOnlyList<SessionDto>>
{
    public async Task<IReadOnlyList<SessionDto>> HandleAsync(GetSessionsQuery request, CancellationToken ct)
    {
        return await db.ExamSessions
            .AsNoTracking()
            .OrderByDescending(s => s.Year)
            .Select(s => new SessionDto(s.Id, s.Year, s.ExamDate, s.Domain, s.MaxScore))
            .ToListAsync(ct);
    }
}
