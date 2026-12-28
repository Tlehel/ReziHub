namespace ReziHub.Api.Features.Sessions;

/// <summary>
/// Summary representation of a residency exam session.
/// </summary>
/// <param name="Id">Unique session identifier.</param>
/// <param name="Year">Calendar year of the exam (2000–2100).</param>
/// <param name="ExamDate">Date when the exam took place.</param>
/// <param name="Domain">Exam domain (e.g., Medicina).</param>
/// <param name="MaxScore">Maximum simple score recorded for the session.</param>
public sealed record SessionDto(
    int Id,
    int Year,
    DateOnly ExamDate,
    string Domain,
    int MaxScore);

/// <summary>
/// Payload for creating a new residency exam session.
/// </summary>
/// <param name="Year">Calendar year of the exam (must be unique, 2000–2100).</param>
/// <param name="ExamDate">Date when the exam took place.</param>
/// <param name="Domain">Exam domain (non-empty, max 100 characters).</param>
/// <param name="MaxScore">Maximum possible simple score (must be positive).</param>
public sealed record CreateSessionRequest(
    int Year,
    DateOnly ExamDate,
    string Domain,
    int MaxScore);
