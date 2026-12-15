namespace AddisEats.Api.Background;

using System.Threading.Channels;

/// <summary>
/// Singleton bounded channel queue applying backpressure when full.
/// </summary>
public sealed class BoundedNotificationQueue : INotificationJobQueue
{
    private readonly Channel<OrderConfirmationEmailJob> _channel;

    public BoundedNotificationQueue(int capacity = 100)
    {
        var options = new BoundedChannelOptions(capacity)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = false
        };

        _channel = Channel.CreateBounded<OrderConfirmationEmailJob>(options);
    }

    public ValueTask EnqueueAsync(OrderConfirmationEmailJob job, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        return _channel.Writer.WriteAsync(job, cancellationToken);
    }

    public IAsyncEnumerable<OrderConfirmationEmailJob> ReadAllAsync(CancellationToken cancellationToken)
    {
        return _channel.Reader.ReadAllAsync(cancellationToken);
    }
}
