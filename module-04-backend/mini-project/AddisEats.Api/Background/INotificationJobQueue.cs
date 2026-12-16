namespace AddisEats.Api.Background;

public interface INotificationJobQueue
{
    ValueTask EnqueueAsync(OrderConfirmationNotificationJob job, CancellationToken cancellationToken = default);
    IAsyncEnumerable<OrderConfirmationNotificationJob> ReadAllAsync(CancellationToken cancellationToken);
}
