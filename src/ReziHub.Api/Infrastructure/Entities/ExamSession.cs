namespace ReziHub.Api.Infrastructure.Entities;

public class ExamSession
{
    public int Id { get; set; }
    public int Year { get; set; }
    public DateOnly ExamDate { get; set; }
    public string Domain { get; set; } = string.Empty;
    public int MaxScore { get; set; }

    public ICollection<ExamResult> ExamResults { get; set; } = [];
    public ICollection<ResidencyOpening> ResidencyOpenings { get; set; } = [];
}
