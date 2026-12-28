using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ReziHub.Api.Features.Allocations;
using ReziHub.Api.Features.Results;
using ReziHub.Api.Features.Sessions;
using ReziHub.Api.Infrastructure;
using ReziHub.Api.Infrastructure.Entities;

namespace ReziHub.Tests;

public class ResultsAndAllocationHandlerTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _db;

    public ResultsAndAllocationHandlerTests()
    {
        // Keep the in-memory SQLite connection open for the lifetime of the test.
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        _db = new AppDbContext(options);
        _db.Database.EnsureCreated();
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    private ExamSession SeedSession(int year = 2025, int maxScore = 1000)
    {
        var session = new ExamSession
        {
            Year = year,
            ExamDate = new DateOnly(year, 11, 16),
            Domain = "Medicina",
            MaxScore = maxScore
        };

        _db.ExamSessions.Add(session);
        _db.SaveChanges();
        return session;
    }

    [Fact]
    public async Task GetResultsQuery_KeysetPagination_PaginatesWithoutOverlapAndSetsNextCursor()
    {
        var session = SeedSession();
        _db.ExamResults.AddRange(
            new ExamResult { ExamSessionId = session.Id, Position = 1, CompetitionNumber = 101, CountyCode = "B", CandidateName = "Candidate 1", SimpleScore = 900, WeightedScore = 690.0 },
            new ExamResult { ExamSessionId = session.Id, Position = 2, CompetitionNumber = 102, CountyCode = "CJ", CandidateName = "Candidate 2", SimpleScore = 880, WeightedScore = 670.0 },
            new ExamResult { ExamSessionId = session.Id, Position = 3, CompetitionNumber = 103, CountyCode = "B", CandidateName = "Candidate 3", SimpleScore = 860, WeightedScore = 650.0 },
            new ExamResult { ExamSessionId = session.Id, Position = 4, CompetitionNumber = 104, CountyCode = "TM", CandidateName = "Candidate 4", SimpleScore = 840, WeightedScore = 630.0 },
            new ExamResult { ExamSessionId = session.Id, Position = 5, CompetitionNumber = 105, CountyCode = "B", CandidateName = "Candidate 5", SimpleScore = 820, WeightedScore = 610.0 });
        await _db.SaveChangesAsync();

        var handler = new GetResultsHandler(_db);

        var page1 = await handler.HandleAsync(new GetResultsQuery(session.Id, AfterPosition: null, PageSize: 2), CancellationToken.None);
        Assert.Equal(GetResultsStatus.Ok, page1.Status);
        Assert.NotNull(page1.Page);
        Assert.True(page1.Page.HasMore);
        Assert.Equal(2, page1.Page.NextAfterPosition);
        Assert.Equal([1, 2], page1.Page.Items.Select(r => r.Position));

        var page2 = await handler.HandleAsync(new GetResultsQuery(session.Id, AfterPosition: page1.Page.NextAfterPosition, PageSize: 2), CancellationToken.None);
        Assert.True(page2.Page!.HasMore);
        Assert.Equal(4, page2.Page.NextAfterPosition);
        Assert.Equal([3, 4], page2.Page.Items.Select(r => r.Position));

        var page3 = await handler.HandleAsync(new GetResultsQuery(session.Id, AfterPosition: page2.Page.NextAfterPosition, PageSize: 2), CancellationToken.None);
        Assert.False(page3.Page!.HasMore);
        Assert.Null(page3.Page.NextAfterPosition);
        Assert.Equal([5], page3.Page.Items.Select(r => r.Position));

        var filtered = await handler.HandleAsync(new GetResultsQuery(session.Id, AfterPosition: null, PageSize: 10, County: "b"), CancellationToken.None);
        Assert.False(filtered.Page!.HasMore);
        Assert.Equal([1, 3, 5], filtered.Page.Items.Select(r => r.Position));
    }

    [Fact]
    public async Task CreateSessionCommand_DuplicateYear_ReturnsConflict()
    {
        SeedSession(year: 2025, maxScore: 944);
        var handler = new CreateSessionHandler(_db);

        var result = await handler.HandleAsync(
            new CreateSessionCommand(2025, new DateOnly(2025, 11, 20), "Medicina", 944),
            CancellationToken.None);

        Assert.Equal(CreateSessionStatus.Conflict, result.Status);
        Assert.Null(result.Session);
    }

    [Fact]
    public async Task CreateAllocationCommand_BelowPassingThreshold_ReturnsBadRequest()
    {
        var session = SeedSession(maxScore: 1000);
        var examResult = new ExamResult
        {
            ExamSessionId = session.Id,
            Position = 100,
            CompetitionNumber = 500,
            CountyCode = "CJ",
            CandidateName = "Low Score Candidate",
            SimpleScore = 599,
            WeightedScore = 450.0
        };
        var opening = new ResidencyOpening
        {
            ExamSessionId = session.Id,
            SpecialtyName = "Cardiology",
            TrainingCenter = "Cluj-Napoca",
            OpeningType = "Loc",
            TotalSlots = 2,
            RemainingSlots = 2
        };
        _db.ExamResults.Add(examResult);
        _db.ResidencyOpenings.Add(opening);
        await _db.SaveChangesAsync();

        var handler = new CreateAllocationHandler(_db);
        var response = await handler.HandleAsync(
            new CreateAllocationCommand(examResult.Id, opening.Id),
            CancellationToken.None);

        Assert.Equal(CreateAllocationStatus.Invalid, response.Status);
        Assert.Empty(_db.SpotAllocations);
    }

    [Fact]
    public async Task CreateAllocationCommand_ValidCandidate_CreatesAllocationAndDecrementsRemainingSlots()
    {
        var session = SeedSession(maxScore: 1000);
        var examResult = new ExamResult
        {
            ExamSessionId = session.Id,
            Position = 1,
            CompetitionNumber = 101,
            CountyCode = "B",
            CandidateName = "Top Candidate",
            SimpleScore = 850,
            WeightedScore = 650.0
        };
        var opening = new ResidencyOpening
        {
            ExamSessionId = session.Id,
            SpecialtyName = "Radiology",
            TrainingCenter = "Bucuresti",
            OpeningType = "Loc",
            TotalSlots = 2,
            RemainingSlots = 2
        };
        _db.ExamResults.Add(examResult);
        _db.ResidencyOpenings.Add(opening);
        await _db.SaveChangesAsync();

        var handler = new CreateAllocationHandler(_db);
        var response = await handler.HandleAsync(
            new CreateAllocationCommand(examResult.Id, opening.Id),
            CancellationToken.None);

        Assert.Equal(CreateAllocationStatus.Created, response.Status);
        Assert.NotNull(response.Allocation);
        Assert.Equal(examResult.Id, response.Allocation.ExamResultId);
        Assert.Equal(opening.Id, response.Allocation.ResidencyOpeningId);

        _db.ChangeTracker.Clear();
        var updatedOpening = await _db.ResidencyOpenings.AsNoTracking().SingleAsync(o => o.Id == opening.Id);
        Assert.Equal(1, updatedOpening.RemainingSlots);
        Assert.Single(await _db.SpotAllocations.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task CreateAllocationCommand_AlreadyAllocatedOrFullOpening_ReturnsConflict()
    {
        var session = SeedSession(maxScore: 1000);
        var firstCandidate = new ExamResult
        {
            ExamSessionId = session.Id,
            Position = 1,
            CompetitionNumber = 101,
            CountyCode = "CJ",
            CandidateName = "First Candidate",
            SimpleScore = 850,
            WeightedScore = 650.0
        };
        var secondCandidate = new ExamResult
        {
            ExamSessionId = session.Id,
            Position = 2,
            CompetitionNumber = 102,
            CountyCode = "TM",
            CandidateName = "Second Candidate",
            SimpleScore = 800,
            WeightedScore = 620.0
        };
        var singleSlotOpening = new ResidencyOpening
        {
            ExamSessionId = session.Id,
            SpecialtyName = "Dermatology",
            TrainingCenter = "Cluj-Napoca",
            OpeningType = "Post",
            TotalSlots = 1,
            RemainingSlots = 1
        };
        _db.ExamResults.AddRange(firstCandidate, secondCandidate);
        _db.ResidencyOpenings.Add(singleSlotOpening);
        await _db.SaveChangesAsync();

        var handler = new CreateAllocationHandler(_db);

        var initial = await handler.HandleAsync(
            new CreateAllocationCommand(firstCandidate.Id, singleSlotOpening.Id),
            CancellationToken.None);
        Assert.Equal(CreateAllocationStatus.Created, initial.Status);

        var duplicateAllocation = await handler.HandleAsync(
            new CreateAllocationCommand(firstCandidate.Id, singleSlotOpening.Id),
            CancellationToken.None);
        Assert.Equal(CreateAllocationStatus.Conflict, duplicateAllocation.Status);

        var fullOpening = await handler.HandleAsync(
            new CreateAllocationCommand(secondCandidate.Id, singleSlotOpening.Id),
            CancellationToken.None);
        Assert.Equal(CreateAllocationStatus.Conflict, fullOpening.Status);

        _db.ChangeTracker.Clear();
        var openingAfter = await _db.ResidencyOpenings.AsNoTracking().SingleAsync(o => o.Id == singleSlotOpening.Id);
        Assert.Equal(0, openingAfter.RemainingSlots);
        Assert.Single(await _db.SpotAllocations.AsNoTracking().ToListAsync());
    }
}
