using Microsoft.EntityFrameworkCore;
using ReziHub.Api.Common.Mediator;
using ReziHub.Api.Infrastructure;
using ReziHub.Api.Infrastructure.Entities;

namespace ReziHub.Api.Features.Openings;

public sealed record CreateOpeningCommand(
    int ExamSessionId,
    string SpecialtyName,
    string TrainingCenter,
    string OpeningType,
    int TotalSlots) : ICommand<CreateOpeningResult>;

public enum CreateOpeningStatus
{
    Created,
    Invalid,
    SessionNotFound
}

public sealed record CreateOpeningResult(
    CreateOpeningStatus Status,
    OpeningDto? Opening = null,
    string? Error = null);

public sealed class CreateOpeningHandler(AppDbContext db)
    : IRequestHandler<CreateOpeningCommand, CreateOpeningResult>
{
    public async Task<CreateOpeningResult> HandleAsync(CreateOpeningCommand request, CancellationToken ct)
    {
        var sessionExists = await db.ExamSessions
            .AsNoTracking()
            .AnyAsync(s => s.Id == request.ExamSessionId, ct);

        if (!sessionExists)
        {
            return new CreateOpeningResult(
                CreateOpeningStatus.SessionNotFound,
                Error: $"Exam session {request.ExamSessionId} was not found.");
        }

        var specialtyName = request.SpecialtyName?.Trim();
        if (string.IsNullOrWhiteSpace(specialtyName))
        {
            return new CreateOpeningResult(
                CreateOpeningStatus.Invalid,
                Error: "SpecialtyName is required.");
        }

        if (specialtyName.Length > 200)
        {
            return new CreateOpeningResult(
                CreateOpeningStatus.Invalid,
                Error: "SpecialtyName must not exceed 200 characters.");
        }

        var trainingCenter = request.TrainingCenter?.Trim();
        if (string.IsNullOrWhiteSpace(trainingCenter))
        {
            return new CreateOpeningResult(
                CreateOpeningStatus.Invalid,
                Error: "TrainingCenter is required.");
        }

        if (trainingCenter.Length > 200)
        {
            return new CreateOpeningResult(
                CreateOpeningStatus.Invalid,
                Error: "TrainingCenter must not exceed 200 characters.");
        }

        var rawType = request.OpeningType?.Trim();
        var openingType = rawType switch
        {
            _ when string.Equals(rawType, "Loc", StringComparison.OrdinalIgnoreCase) => "Loc",
            _ when string.Equals(rawType, "Post", StringComparison.OrdinalIgnoreCase) => "Post",
            _ => null
        };

        if (openingType is null)
        {
            return new CreateOpeningResult(
                CreateOpeningStatus.Invalid,
                Error: "OpeningType must be 'Loc' or 'Post'.");
        }

        if (request.TotalSlots <= 0)
        {
            return new CreateOpeningResult(
                CreateOpeningStatus.Invalid,
                Error: "TotalSlots must be greater than 0.");
        }

        var opening = new ResidencyOpening
        {
            ExamSessionId = request.ExamSessionId,
            SpecialtyName = specialtyName,
            TrainingCenter = trainingCenter,
            OpeningType = openingType,
            TotalSlots = request.TotalSlots,
            RemainingSlots = request.TotalSlots
        };

        db.ResidencyOpenings.Add(opening);
        await db.SaveChangesAsync(ct);

        var dto = new OpeningDto(
            opening.Id,
            opening.ExamSessionId,
            opening.SpecialtyName,
            opening.TrainingCenter,
            opening.OpeningType,
            opening.TotalSlots,
            opening.RemainingSlots);

        return new CreateOpeningResult(CreateOpeningStatus.Created, Opening: dto);
    }
}
