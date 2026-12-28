using Microsoft.EntityFrameworkCore;
using ReziHub.Api.Common.Mediator;
using ReziHub.Api.Infrastructure;
using ReziHub.Api.Infrastructure.Entities;

namespace ReziHub.Api.Features.Sessions;

public sealed record CreateSessionCommand(
    int Year,
    DateOnly ExamDate,
    string Domain,
    int MaxScore) : ICommand<CreateSessionResult>;

public enum CreateSessionStatus
{
    Created,
    Invalid,
    Conflict
}

public sealed record CreateSessionResult(
    CreateSessionStatus Status,
    SessionDto? Session = null,
    string? Error = null);

public sealed class CreateSessionHandler(AppDbContext db)
    : IRequestHandler<CreateSessionCommand, CreateSessionResult>
{
    public async Task<CreateSessionResult> HandleAsync(CreateSessionCommand request, CancellationToken ct)
    {
        if (request.Year is < 2000 or > 2100)
        {
            return new CreateSessionResult(
                CreateSessionStatus.Invalid,
                Error: "Year must be between 2000 and 2100.");
        }

        if (request.MaxScore <= 0)
        {
            return new CreateSessionResult(
                CreateSessionStatus.Invalid,
                Error: "MaxScore must be greater than 0.");
        }

        var domain = request.Domain?.Trim();
        if (string.IsNullOrWhiteSpace(domain))
        {
            return new CreateSessionResult(
                CreateSessionStatus.Invalid,
                Error: "Domain is required.");
        }

        if (domain.Length > 100)
        {
            return new CreateSessionResult(
                CreateSessionStatus.Invalid,
                Error: "Domain must not exceed 100 characters.");
        }

        var yearExists = await db.ExamSessions.AnyAsync(s => s.Year == request.Year, ct);
        if (yearExists)
        {
            return new CreateSessionResult(
                CreateSessionStatus.Conflict,
                Error: $"An exam session for year {request.Year} already exists.");
        }

        var session = new ExamSession
        {
            Year = request.Year,
            ExamDate = request.ExamDate,
            Domain = domain,
            MaxScore = request.MaxScore
        };

        db.ExamSessions.Add(session);
        await db.SaveChangesAsync(ct);

        var dto = new SessionDto(session.Id, session.Year, session.ExamDate, session.Domain, session.MaxScore);
        return new CreateSessionResult(CreateSessionStatus.Created, Session: dto);
    }
}
