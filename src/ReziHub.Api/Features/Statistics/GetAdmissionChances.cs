using Microsoft.EntityFrameworkCore;
using ReziHub.Analytics.FSharp;
using ReziHub.Api.Common.Mediator;
using ReziHub.Api.Infrastructure;

namespace ReziHub.Api.Features.Statistics;

public sealed record GetAdmissionChancesQuery(
    int ExamSessionId,
    int Score,
    string? TrainingCenter) : IQuery<GetAdmissionChancesResult>;

public enum GetAdmissionChancesStatus
{
    Ok,
    Invalid,
    SessionNotFound
}

public sealed record GetAdmissionChancesResult(
    GetAdmissionChancesStatus Status,
    IReadOnlyList<ChanceAssessment>? Assessments = null,
    string? Error = null);

public sealed class GetAdmissionChancesHandler(AppDbContext db)
    : IRequestHandler<GetAdmissionChancesQuery, GetAdmissionChancesResult>
{
    public async Task<GetAdmissionChancesResult> HandleAsync(GetAdmissionChancesQuery request, CancellationToken ct)
    {
        if (request.Score < 0)
        {
            return new GetAdmissionChancesResult(
                GetAdmissionChancesStatus.Invalid,
                Error: "Score must be greater than or equal to 0.");
        }

        var session = await db.ExamSessions
            .AsNoTracking()
            .Where(s => s.Id == request.ExamSessionId)
            .Select(s => new { s.MaxScore })
            .FirstOrDefaultAsync(ct);

        if (session is null)
        {
            return new GetAdmissionChancesResult(
                GetAdmissionChancesStatus.SessionNotFound,
                Error: $"Exam session {request.ExamSessionId} was not found.");
        }

        var allSimpleScores = await db.ExamResults
            .AsNoTracking()
            .Where(r => r.ExamSessionId == request.ExamSessionId)
            .Select(r => r.SimpleScore)
            .ToArrayAsync(ct);

        var openingsQuery = db.ResidencyOpenings
            .AsNoTracking()
            .Where(o => o.ExamSessionId == request.ExamSessionId);

        if (!string.IsNullOrWhiteSpace(request.TrainingCenter))
        {
            var center = request.TrainingCenter.Trim().ToLower();
            openingsQuery = openingsQuery.Where(o => o.TrainingCenter.ToLower().Contains(center));
        }

        var openings = await openingsQuery
            .OrderBy(o => o.SpecialtyName)
            .ThenBy(o => o.TrainingCenter)
            .Select(o => new OpeningSample(
                o.Id,
                o.SpecialtyName,
                o.TrainingCenter,
                o.OpeningType,
                o.RemainingSlots))
            .ToArrayAsync(ct);

        var assessments = ScoringEngine.EvaluateChances(
            session.MaxScore,
            openings,
            request.Score,
            allSimpleScores);

        return new GetAdmissionChancesResult(GetAdmissionChancesStatus.Ok, Assessments: assessments);
    }
}
