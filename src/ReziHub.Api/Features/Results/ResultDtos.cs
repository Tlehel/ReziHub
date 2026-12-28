namespace ReziHub.Api.Features.Results;

/// <summary>
/// Summary of a single candidate's residency exam result.
/// </summary>
/// <param name="Id">Unique exam result identifier.</param>
/// <param name="ExamSessionId">Associated exam session ID.</param>
/// <param name="Position">National ranking position within the session.</param>
/// <param name="CompetitionNumber">Official candidate competition number.</param>
/// <param name="CountyCode">Two-letter county code (uppercase).</param>
/// <param name="CandidateName">Candidate name or anonymized placeholder.</param>
/// <param name="IsAnonymous">Whether the candidate requested anonymity.</param>
/// <param name="SimpleScore">Raw simple exam score.</param>
/// <param name="WeightedScore">Weighted exam score.</param>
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

/// <summary>
/// Detailed candidate exam result enriched with F# analytics.
/// </summary>
/// <param name="Id">Unique exam result identifier.</param>
/// <param name="ExamSessionId">Associated exam session ID.</param>
/// <param name="Position">National ranking position within the session.</param>
/// <param name="CompetitionNumber">Official candidate competition number.</param>
/// <param name="CountyCode">Two-letter county code (uppercase).</param>
/// <param name="CandidateName">Candidate name or anonymized placeholder.</param>
/// <param name="IsAnonymous">Whether the candidate requested anonymity.</param>
/// <param name="SimpleScore">Raw simple exam score.</param>
/// <param name="WeightedScore">Weighted exam score.</param>
/// <param name="Passed">Whether the score meets the 60% passing threshold.</param>
/// <param name="ScoreBand">Performance band ("Top10Percent", "Passed", or "Failed").</param>
/// <param name="Percentile">Candidate percentile relative to all scores in the session.</param>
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

/// <summary>
/// Keyset-paginated response envelope.
/// </summary>
/// <typeparam name="T">Type of items returned on the page.</typeparam>
/// <param name="Items">Results in the current page.</param>
/// <param name="PageSize">Requested page size limit.</param>
/// <param name="NextAfterPosition">Cursor to pass as afterPosition for the next page, or null when exhausted.</param>
/// <param name="HasMore">Indicates whether more results exist after this page.</param>
public sealed record KeysetPageResponse<T>(
    IReadOnlyList<T> Items,
    int PageSize,
    int? NextAfterPosition,
    bool HasMore);

/// <summary>
/// Summary returned after importing exam results from CSV.
/// </summary>
/// <param name="ImportedCount">Number of new rows inserted into the database.</param>
/// <param name="SkippedCount">Number of duplicate or malformed rows skipped.</param>
public sealed record ImportResultsResponse(
    int ImportedCount,
    int SkippedCount);
