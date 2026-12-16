namespace AddisEats.Api.Models;

public enum ComplaintStatus
{
    Open,
    InReview,
    Resolved
}

public sealed class Complaint
{
    public int Id { get; set; }
    public Guid CustomerId { get; set; }
    public int? OrderId { get; set; }
    public string Description { get; set; } = string.Empty;
    public ComplaintStatus Status { get; set; } = ComplaintStatus.Open;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Classification? Classification { get; set; }
}
