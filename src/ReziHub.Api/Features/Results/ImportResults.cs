using Microsoft.EntityFrameworkCore;
using ReziHub.Api.Common.Mediator;
using ReziHub.Api.Infrastructure;
using ReziHub.Api.Infrastructure.Entities;

namespace ReziHub.Api.Features.Results;

public sealed record ImportResultsCommand(
    int ExamSessionId,
    Stream CsvStream) : ICommand<ImportResultsResult>;

public enum ImportResultsStatus
{
    Ok,
    Invalid,
    SessionNotFound
}

public sealed record ImportResultsResult(
    ImportResultsStatus Status,
    ImportResultsResponse? Response = null,
    string? Error = null);

public sealed class ImportResultsHandler(AppDbContext db)
    : IRequestHandler<ImportResultsCommand, ImportResultsResult>
{
    private const int BatchSize = 2000;

    public async Task<ImportResultsResult> HandleAsync(ImportResultsCommand request, CancellationToken ct)
    {
        var session = await db.ExamSessions
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == request.ExamSessionId, ct);

        if (session is null)
        {
            return new ImportResultsResult(
                ImportResultsStatus.SessionNotFound,
                Error: $"Exam session {request.ExamSessionId} was not found.");
        }

        var parsed = await CsvResultParser.ParseAsync(request.CsvStream, ct);
        if (!parsed.HasValidHeader)
        {
            return new ImportResultsResult(
                ImportResultsStatus.Invalid,
                Error: "Invalid CSV header. Expected columns: Pozitie, Nr_Concurs, Judet, Nume_Prenume, Scor_Simplu, Scor_Ponderat.");
        }

        var existingNumbers = (await db.ExamResults
            .AsNoTracking()
            .Where(r => r.ExamSessionId == request.ExamSessionId)
            .Select(r => r.CompetitionNumber)
            .ToListAsync(ct))
            .ToHashSet();

        var newRows = new List<ExamResult>(parsed.Rows.Count);
        var skippedCount = parsed.SkippedLines;
        var maxImportedScore = session.MaxScore;

        foreach (var row in parsed.Rows)
        {
            if (!existingNumbers.Add(row.CompetitionNumber))
            {
                skippedCount++;
                continue;
            }

            if (row.SimpleScore > maxImportedScore)
            {
                maxImportedScore = row.SimpleScore;
            }

            newRows.Add(new ExamResult
            {
                ExamSessionId = request.ExamSessionId,
                Position = row.Position,
                CompetitionNumber = row.CompetitionNumber,
                CountyCode = row.CountyCode,
                CandidateName = row.CandidateName,
                IsAnonymous = row.IsAnonymous,
                SimpleScore = row.SimpleScore,
                WeightedScore = row.WeightedScore
            });
        }

        if (newRows.Count > 0)
        {
            var previousAutoDetect = db.ChangeTracker.AutoDetectChangesEnabled;
            db.ChangeTracker.AutoDetectChangesEnabled = false;
            try
            {
                for (var i = 0; i < newRows.Count; i += BatchSize)
                {
                    var count = Math.Min(BatchSize, newRows.Count - i);
                    db.ExamResults.AddRange(newRows.GetRange(i, count));
                    await db.SaveChangesAsync(ct);
                    db.ChangeTracker.Clear();
                }
            }
            finally
            {
                db.ChangeTracker.AutoDetectChangesEnabled = previousAutoDetect;
            }

            if (maxImportedScore > session.MaxScore)
            {
                var trackedSession = await db.ExamSessions.FirstAsync(s => s.Id == request.ExamSessionId, ct);
                trackedSession.MaxScore = maxImportedScore;
                await db.SaveChangesAsync(ct);
            }
        }

        return new ImportResultsResult(
            ImportResultsStatus.Ok,
            Response: new ImportResultsResponse(newRows.Count, skippedCount));
    }
}
