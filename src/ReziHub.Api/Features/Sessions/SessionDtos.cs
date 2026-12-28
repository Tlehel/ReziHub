namespace ReziHub.Api.Features.Sessions;

public sealed record SessionDto(
    int Id,
    int Year,
    DateOnly ExamDate,
    string Domain,
    int MaxScore);

public sealed record CreateSessionRequest(
    int Year,
    DateOnly ExamDate,
    string Domain,
    int MaxScore);
