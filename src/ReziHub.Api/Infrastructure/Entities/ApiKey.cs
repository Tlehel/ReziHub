namespace ReziHub.Api.Infrastructure.Entities;

public class ApiKey
{
    public int Id { get; set; }
    public string OwnerName { get; set; } = string.Empty;
    public string KeyHash { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
}
