namespace ReziHub.Api.Features.Openings;

public sealed record OpeningDto(
    int Id,
    int ExamSessionId,
    string SpecialtyName,
    string TrainingCenter,
    string OpeningType,
    int TotalSlots,
    int RemainingSlots);

public sealed record CreateOpeningRequest(
    string SpecialtyName,
    string TrainingCenter,
    string OpeningType,
    int TotalSlots);
