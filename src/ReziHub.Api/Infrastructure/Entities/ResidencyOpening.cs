namespace ReziHub.Api.Infrastructure.Entities;

public class ResidencyOpening
{
    public int Id { get; set; }
    public int ExamSessionId { get; set; }
    public string SpecialtyName { get; set; } = string.Empty;
    public string TrainingCenter { get; set; } = string.Empty;
    public string OpeningType { get; set; } = string.Empty; // "Loc" or "Post"
    public int TotalSlots { get; set; }
    public int RemainingSlots { get; set; }

    public ExamSession ExamSession { get; set; } = null!;
    public ICollection<SpotAllocation> SpotAllocations { get; set; } = [];
}
