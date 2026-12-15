namespace AddisEats.Api.Background;

/// <summary>
/// Bounded producer/consumer queue for deferred notification jobs.
/// </summary>
public interface INotificationJobQueue
{
    ValueTask EnqueueAsync(OrderConfirmationEmailJob job, CancellationToken cancellationToken = default);
    IAsyncEnumerable<OrderConfirmationEmailJob> ReadAllAsync(CancellationToken cancellationToken);
}
