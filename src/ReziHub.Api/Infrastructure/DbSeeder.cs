using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using ReziHub.Api.Infrastructure.Auth;
using ReziHub.Api.Infrastructure.Entities;

namespace ReziHub.Api.Infrastructure;

public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        if (db.Database.GetMigrations().Any())
        {
            await db.Database.MigrateAsync(ct);
        }
        else
        {
            await db.Database.EnsureCreatedAsync(ct);
        }

        // Development-only API key seeding; never seed a hardcoded dev key in production.
        var env = scope.ServiceProvider.GetRequiredService<IHostEnvironment>();
        if (env.IsDevelopment() && !await db.ApiKeys.AnyAsync(ct))
        {
            db.ApiKeys.Add(new ApiKey
            {
                OwnerName = "LocalDev",
                KeyHash = ApiKeyHasher.Hash("rezihub-dev-key-2026"),
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            });

            await db.SaveChangesAsync(ct);
        }

        if (!await db.ExamSessions.AnyAsync(ct))
        {
            db.ExamSessions.AddRange(
                new ExamSession
                {
                    Year = 2023,
                    ExamDate = new DateOnly(2023, 11, 19),
                    Domain = "Medicina",
                    MaxScore = 936
                },
                new ExamSession
                {
                    Year = 2024,
                    ExamDate = new DateOnly(2024, 11, 17),
                    Domain = "Medicina",
                    MaxScore = 937
                },
                new ExamSession
                {
                    Year = 2025,
                    ExamDate = new DateOnly(2025, 11, 16),
                    Domain = "Medicina",
                    MaxScore = 944
                });

            await db.SaveChangesAsync(ct);
        }

        if (!await db.ResidencyOpenings.AnyAsync(ct))
        {
            var session2025 = await db.ExamSessions
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Year == 2025, ct);

            if (session2025 is null)
            {
                return;
            }

            var sessionId = session2025.Id;

            db.ResidencyOpenings.AddRange(
                NewOpening(sessionId, "Cardiologie", "Cluj-Napoca", "Loc", 18),
                NewOpening(sessionId, "Cardiologie", "Bucuresti", "Loc", 35),
                NewOpening(sessionId, "Cardiologie", "Targu Mures", "Post", 4),
                NewOpening(sessionId, "Dermatovenerologie", "Cluj-Napoca", "Loc", 8),
                NewOpening(sessionId, "Dermatovenerologie", "Bucuresti", "Post", 3),
                NewOpening(sessionId, "Radiologie - imagistica medicala", "Bucuresti", "Loc", 28),
                NewOpening(sessionId, "Radiologie - imagistica medicala", "Iasi", "Loc", 12),
                NewOpening(sessionId, "Radiologie - imagistica medicala", "Timisoara", "Post", 2),
                NewOpening(sessionId, "Medicina de familie", "Cluj-Napoca", "Loc", 45),
                NewOpening(sessionId, "Medicina de familie", "Targu Mures", "Post", 10),
                NewOpening(sessionId, "Chirurgie generala", "Bucuresti", "Loc", 24),
                NewOpening(sessionId, "Chirurgie generala", "Iasi", "Post", 5),
                NewOpening(sessionId, "Pediatrie", "Timisoara", "Loc", 16),
                NewOpening(sessionId, "Neurologie", "Cluj-Napoca", "Loc", 11),
                NewOpening(sessionId, "Psihiatrie", "Iasi", "Post", 6));

            await db.SaveChangesAsync(ct);
        }

        await SeedExamResultsAsync(db, ct);
    }

    private static async Task SeedExamResultsAsync(AppDbContext db, CancellationToken ct)
    {
        const int batchSize = 2000;

        var sessions = await db.ExamSessions
            .AsNoTracking()
            .Where(s => s.Year == 2023 || s.Year == 2024 || s.Year == 2025)
            .OrderBy(s => s.Year)
            .ToListAsync(ct);

        foreach (var session in sessions)
        {
            var csvPath = Path.Combine(AppContext.BaseDirectory, "data", $"{session.Year}.csv");
            if (!File.Exists(csvPath))
            {
                continue;
            }

            var hasResults = await db.ExamResults
                .AsNoTracking()
                .AnyAsync(r => r.ExamSessionId == session.Id, ct);

            if (hasResults)
            {
                continue;
            }

            await using var stream = File.OpenRead(csvPath);
            var parsed = await CsvResultParser.ParseAsync(stream, ct);
            if (!parsed.HasValidHeader || parsed.Rows.Count == 0)
            {
                continue;
            }

            var maxSimpleScore = parsed.Rows[0].SimpleScore;
            var entities = new List<ExamResult>(parsed.Rows.Count);
            foreach (var row in parsed.Rows)
            {
                if (row.SimpleScore > maxSimpleScore)
                {
                    maxSimpleScore = row.SimpleScore;
                }

                entities.Add(new ExamResult
                {
                    ExamSessionId = session.Id,
                    Position = row.Position,
                    CompetitionNumber = row.CompetitionNumber,
                    CountyCode = row.CountyCode,
                    CandidateName = row.CandidateName,
                    IsAnonymous = row.IsAnonymous,
                    SimpleScore = row.SimpleScore,
                    WeightedScore = row.WeightedScore
                });
            }

            var previousAutoDetect = db.ChangeTracker.AutoDetectChangesEnabled;
            db.ChangeTracker.AutoDetectChangesEnabled = false;
            try
            {
                for (var i = 0; i < entities.Count; i += batchSize)
                {
                    var count = Math.Min(batchSize, entities.Count - i);
                    db.ExamResults.AddRange(entities.GetRange(i, count));
                    await db.SaveChangesAsync(ct);
                    db.ChangeTracker.Clear();
                }
            }
            finally
            {
                db.ChangeTracker.AutoDetectChangesEnabled = previousAutoDetect;
            }

            if (session.MaxScore != maxSimpleScore)
            {
                var trackedSession = await db.ExamSessions.FirstAsync(s => s.Id == session.Id, ct);
                trackedSession.MaxScore = maxSimpleScore;
                await db.SaveChangesAsync(ct);
            }
        }
    }

    private static ResidencyOpening NewOpening(
        int sessionId,
        string specialtyName,
        string trainingCenter,
        string openingType,
        int totalSlots) => new()
    {
        ExamSessionId = sessionId,
        SpecialtyName = specialtyName,
        TrainingCenter = trainingCenter,
        OpeningType = openingType,
        TotalSlots = totalSlots,
        RemainingSlots = totalSlots
    };
}
