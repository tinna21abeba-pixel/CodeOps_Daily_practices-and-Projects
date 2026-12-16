namespace AddisEats.Api.Services.Complaints;

using System.Collections.Concurrent;
using AddisEats.Api.Common;
using AddisEats.Api.DTOs;
using AddisEats.Api.Models;

public interface IComplaintService
{
    Complaint Create(CreateComplaintRequest request, Guid customerId);
    Result<Complaint> GetById(int id);
    IEnumerable<Complaint> GetAll();
    bool TryAttachClassification(int complaintId, Classification classification);
}

public sealed class ComplaintService : IComplaintService
{
    private readonly ConcurrentDictionary<int, Complaint> _complaints = new();
    private int _nextId;

    public Complaint Create(CreateComplaintRequest request, Guid customerId)
    {
        var id = Interlocked.Increment(ref _nextId);
        var complaint = new Complaint
        {
            Id = id,
            CustomerId = customerId,
            OrderId = request.OrderId,
            Description = request.Description.Trim(),
            Status = ComplaintStatus.Open,
            CreatedAt = DateTime.UtcNow,
            Classification = null
        };

        _complaints[id] = complaint;
        return complaint;
    }

    public Result<Complaint> GetById(int id)
    {
        if (!_complaints.TryGetValue(id, out var complaint))
        {
            return Result<Complaint>.Failure(Error.ComplaintNotFound(id));
        }

        return Result<Complaint>.Success(complaint);
    }

    public IEnumerable<Complaint> GetAll() =>
        _complaints.Values.OrderBy(c => c.Id);

    public bool TryAttachClassification(int complaintId, Classification classification)
    {
        if (!_complaints.TryGetValue(complaintId, out var complaint))
        {
            return false;
        }

        complaint.Classification = classification;
        return true;
    }
}
