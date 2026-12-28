using Microsoft.EntityFrameworkCore;
using Npgsql;
using ReziHub.Analytics.FSharp;
using ReziHub.Api.Common.Mediator;
using ReziHub.Api.Infrastructure;
using ReziHub.Api.Infrastructure.Entities;

namespace ReziHub.Api.Features.Allocations;

public sealed record CreateAllocationCommand(
    int ExamResultId,
    int ResidencyOpeningId) : ICommand<CreateAllocationResult>;

public enum CreateAllocationStatus
{
    Created,
    NotFound,
    Invalid,
    Conflict
}

public sealed record CreateAllocationResult(
    CreateAllocationStatus Status,
    AllocationDto? Allocation = null,
    string? Error = null);

public sealed class CreateAllocationHandler(AppDbContext db)
    : IRequestHandler<CreateAllocationCommand, CreateAllocationResult>
{
    public async Task<CreateAllocationResult> HandleAsync(
        CreateAllocationCommand request,
        CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var examResult = await db.ExamResults
            .AsNoTracking()
            .Include(r => r.ExamSession)
            .FirstOrDefaultAsync(r => r.Id == request.ExamResultId, ct);

        if (examResult is null)
        {
            return new CreateAllocationResult(
                CreateAllocationStatus.NotFound,
                Error: $"Exam result {request.ExamResultId} was not found.");
        }

        var opening = await db.ResidencyOpenings
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == request.ResidencyOpeningId, ct);

        if (opening is null)
        {
            return new CreateAllocationResult(
                CreateAllocationStatus.NotFound,
                Error: $"Residency opening {request.ResidencyOpeningId} was not found.");
        }

        if (examResult.ExamSessionId != opening.ExamSessionId)
        {
            return new CreateAllocationResult(
                CreateAllocationStatus.Invalid,
                Error: "Exam result and residency opening must belong to the same exam session.");
        }

        var threshold = ScoringEngine.PassingThreshold(examResult.ExamSession.MaxScore);
        if (examResult.SimpleScore < threshold)
        {
            return new CreateAllocationResult(
                CreateAllocationStatus.Invalid,
                Error: $"Candidate score ({examResult.SimpleScore}) is below the passing threshold ({threshold}).");
        }

        var alreadyAllocated = await db.SpotAllocations
            .AsNoTracking()
            .AnyAsync(a => a.ExamResultId == request.ExamResultId, ct);

        if (alreadyAllocated)
        {
            return new CreateAllocationResult(
                CreateAllocationStatus.Conflict,
                Error: $"Exam result {request.ExamResultId} already has an allocated residency spot.");
        }

        try
        {
            var updatedRows = await db.ResidencyOpenings
                .Where(o => o.Id == request.ResidencyOpeningId && o.RemainingSlots > 0)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(o => o.RemainingSlots, o => o.RemainingSlots - 1),
                    ct);

            if (updatedRows == 0)
            {
                await transaction.RollbackAsync(ct);
                return new CreateAllocationResult(
                    CreateAllocationStatus.Conflict,
                    Error: $"Residency opening {request.ResidencyOpeningId} has no remaining slots.");
            }

            var allocation = new SpotAllocation
            {
                ExamResultId = request.ExamResultId,
                ResidencyOpeningId = request.ResidencyOpeningId,
                AllocatedAt = DateTime.UtcNow
            };

            db.SpotAllocations.Add(allocation);
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            var dto = new AllocationDto(
                allocation.Id,
                examResult.Id,
                examResult.ExamSessionId,
                examResult.Position,
                examResult.CompetitionNumber,
                examResult.CandidateName,
                examResult.SimpleScore,
                opening.Id,
                opening.SpecialtyName,
                opening.TrainingCenter,
                opening.OpeningType,
                allocation.AllocatedAt);

            return new CreateAllocationResult(CreateAllocationStatus.Created, Allocation: dto);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            await transaction.RollbackAsync(ct);
            return new CreateAllocationResult(
                CreateAllocationStatus.Conflict,
                Error: $"Exam result {request.ExamResultId} already has an allocated residency spot.");
        }
    }
}
