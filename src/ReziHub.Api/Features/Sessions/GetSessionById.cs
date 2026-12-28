using Microsoft.EntityFrameworkCore;
using ReziHub.Api.Common.Mediator;
using ReziHub.Api.Infrastructure;

namespace ReziHub.Api.Features.Sessions;

public sealed record GetSessionByIdQuery(int Id) : IQuery<SessionDto?>;

public sealed class GetSessionByIdHandler(AppDbContext db)
    : IRequestHandler<GetSessionByIdQuery, SessionDto?>
{
    public async Task<SessionDto?> HandleAsync(GetSessionByIdQuery request, CancellationToken ct)
    {
        return await db.ExamSessions
            .AsNoTracking()
            .Where(s => s.Id == request.Id)
            .Select(s => new SessionDto(s.Id, s.Year, s.ExamDate, s.Domain, s.MaxScore))
            .FirstOrDefaultAsync(ct);
    }
}
