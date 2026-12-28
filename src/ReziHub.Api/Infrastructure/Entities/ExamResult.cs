namespace ReziHub.Api.Infrastructure.Entities;

public class ExamResult
{
    public int Id { get; set; }
    public int ExamSessionId { get; set; }
    public int Position { get; set; }
    public int CompetitionNumber { get; set; }
    public string CountyCode { get; set; } = string.Empty;
    public string CandidateName { get; set; } = string.Empty;
    public bool IsAnonymous { get; set; }
    public int SimpleScore { get; set; }
    public double WeightedScore { get; set; }

    public ExamSession ExamSession { get; set; } = null!;
    public SpotAllocation? SpotAllocation { get; set; }
}
