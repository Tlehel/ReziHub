namespace ReziHub.Api.Infrastructure.Entities;

public class SpotAllocation
{
    public int Id { get; set; }
    public int ExamResultId { get; set; }
    public int ResidencyOpeningId { get; set; }
    public DateTime AllocatedAt { get; set; }

    public ExamResult ExamResult { get; set; } = null!;
    public ResidencyOpening ResidencyOpening { get; set; } = null!;
}
