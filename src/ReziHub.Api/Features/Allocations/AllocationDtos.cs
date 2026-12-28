namespace ReziHub.Api.Features.Allocations;

/// <summary>
/// Payload for assigning a residency opening slot to a candidate exam result.
/// </summary>
/// <param name="ExamResultId">ID of the candidate exam result to allocate.</param>
/// <param name="ResidencyOpeningId">ID of the target residency opening.</param>
public sealed record CreateAllocationRequest(
    int ExamResultId,
    int ResidencyOpeningId);

/// <summary>
/// Details of a confirmed repartiție spot allocation.
/// </summary>
/// <param name="Id">Unique allocation identifier.</param>
/// <param name="ExamResultId">Allocated candidate exam result ID.</param>
/// <param name="ExamSessionId">Associated exam session ID.</param>
/// <param name="Position">Candidate national ranking position.</param>
/// <param name="CompetitionNumber">Candidate competition number.</param>
/// <param name="CandidateName">Candidate name or anonymized placeholder.</param>
/// <param name="SimpleScore">Candidate simple exam score.</param>
/// <param name="ResidencyOpeningId">Allocated residency opening ID.</param>
/// <param name="SpecialtyName">Assigned medical specialty name.</param>
/// <param name="TrainingCenter">Assigned training center city.</param>
/// <param name="OpeningType">Opening type ("Loc" or "Post").</param>
/// <param name="AllocatedAt">UTC timestamp when the allocation was recorded.</param>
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
