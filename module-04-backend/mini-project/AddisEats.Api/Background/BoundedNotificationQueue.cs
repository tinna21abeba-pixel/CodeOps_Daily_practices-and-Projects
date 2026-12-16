namespace AddisEats.Api.Background;

using System.Threading.Channels;

public sealed class BoundedNotificationQueue : INotificationJobQueue
{
    private readonly Channel<OrderConfirmationNotificationJob> _channel;

    public BoundedNotificationQueue(int capacity = 100)
    {
        var options = new BoundedChannelOptions(capacity)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = false
        };

        _channel = Channel.CreateBounded<OrderConfirmationNotificationJob>(options);
    }

    public ValueTask EnqueueAsync(OrderConfirmationNotificationJob job, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        return _channel.Writer.WriteAsync(job, cancellationToken);
    }

    public IAsyncEnumerable<OrderConfirmationNotificationJob> ReadAllAsync(CancellationToken cancellationToken) =>
        _channel.Reader.ReadAllAsync(cancellationToken);
}
