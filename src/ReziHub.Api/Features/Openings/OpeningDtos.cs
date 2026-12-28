namespace ReziHub.Api.Features.Openings;

/// <summary>
/// Representation of a residency opening (Loc or Post) in an exam session.
/// </summary>
/// <param name="Id">Unique opening identifier.</param>
/// <param name="ExamSessionId">Associated exam session ID.</param>
/// <param name="SpecialtyName">Medical specialty name.</param>
/// <param name="TrainingCenter">University training center city.</param>
/// <param name="OpeningType">Opening type ("Loc" or "Post").</param>
/// <param name="TotalSlots">Total number of published slots.</param>
/// <param name="RemainingSlots">Currently available unallocated slots.</param>
public sealed record OpeningDto(
    int Id,
    int ExamSessionId,
    string SpecialtyName,
    string TrainingCenter,
    string OpeningType,
    int TotalSlots,
    int RemainingSlots);

/// <summary>
/// Payload for creating a new residency opening.
/// </summary>
/// <param name="SpecialtyName">Medical specialty name (max 200 characters).</param>
/// <param name="TrainingCenter">University training center city (max 200 characters).</param>
/// <param name="OpeningType">Opening type ("Loc" or "Post").</param>
/// <param name="TotalSlots">Initial number of slots (must be positive).</param>
public sealed record CreateOpeningRequest(
    string SpecialtyName,
    string TrainingCenter,
    string OpeningType,
    int TotalSlots);
