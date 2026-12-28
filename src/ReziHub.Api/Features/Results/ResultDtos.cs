namespace ReziHub.Api.Features.Results;

public sealed record ExamResultDto(
    int Id,
    int ExamSessionId,
    int Position,
    int CompetitionNumber,
    string CountyCode,
    string CandidateName,
    bool IsAnonymous,
    int SimpleScore,
    double WeightedScore);

public sealed record ExamResultDetailDto(
    int Id,
    int ExamSessionId,
    int Position,
    int CompetitionNumber,
    string CountyCode,
    string CandidateName,
    bool IsAnonymous,
    int SimpleScore,
    double WeightedScore,
    bool Passed,
    string ScoreBand,
    double Percentile);

public sealed record KeysetPageResponse<T>(
    IReadOnlyList<T> Items,
    int PageSize,
    int? NextAfterPosition,
    bool HasMore);

public sealed record ImportResultsResponse(
    int ImportedCount,
    int SkippedCount);
