namespace AddisEats.Api.DTOs;

using System.ComponentModel.DataAnnotations;
using AddisEats.Api.Models;

public sealed class CreateComplaintRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Order ID must be greater than zero.")]
    public int? OrderId { get; set; }

    [Required(ErrorMessage = "Complaint description is required.")]
    [MinLength(5, ErrorMessage = "Complaint description must be at least 5 characters long.")]
    [StringLength(2000, ErrorMessage = "Complaint description cannot exceed 2000 characters.")]
    public string Description { get; set; } = string.Empty;
}

public sealed record ComplaintResponse(
    int Id,
    int? OrderId,
    string Description,
    ComplaintStatus Status,
    DateTime CreatedAt)
{
    public static ComplaintResponse From(Complaint complaint) =>
        new(
            complaint.Id,
            complaint.OrderId,
            complaint.Description,
            complaint.Status,
            complaint.CreatedAt);
}

public sealed record ComplaintClassificationSummary(
    ComplaintCategory Category,
    double Confidence,
    bool CoercedToOther);

public sealed record ComplaintAdminResponse(
    int Id,
    Guid CustomerId,
    int? OrderId,
    string Description,
    ComplaintStatus Status,
    DateTime CreatedAt,
    ComplaintClassificationSummary? Classification)
{
    public static ComplaintAdminResponse From(Complaint complaint) =>
        new(
            complaint.Id,
            complaint.CustomerId,
            complaint.OrderId,
            complaint.Description,
            complaint.Status,
            complaint.CreatedAt,
            complaint.Classification is null
                ? null
                : new ComplaintClassificationSummary(
                    complaint.Classification.Category,
                    complaint.Classification.Confidence,
                    complaint.Classification.CoercedToOther));
}
