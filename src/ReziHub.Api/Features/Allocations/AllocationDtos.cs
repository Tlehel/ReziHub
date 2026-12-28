namespace ReziHub.Api.Features.Allocations;

public sealed record CreateAllocationRequest(
    int ExamResultId,
    int ResidencyOpeningId);

public sealed record AllocationDto(
    int Id,
    int ExamResultId,
    int ExamSessionId,
    int Position,
    int CompetitionNumber,
    string CandidateName,
    int SimpleScore,
    int ResidencyOpeningId,
    string SpecialtyName,
    string TrainingCenter,
    string OpeningType,
    DateTime AllocatedAt);
