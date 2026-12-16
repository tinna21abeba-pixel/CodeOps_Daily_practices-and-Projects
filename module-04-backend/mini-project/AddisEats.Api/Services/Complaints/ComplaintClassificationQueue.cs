namespace AddisEats.Api.Services.Complaints;

using System.Threading.Channels;

public interface IComplaintClassificationQueue
{
    ValueTask EnqueueAsync(int complaintId, CancellationToken cancellationToken = default);
    IAsyncEnumerable<int> DequeueAllAsync(CancellationToken cancellationToken);
}

public sealed class ChannelComplaintClassificationQueue : IComplaintClassificationQueue
{
    private readonly Channel<int> _channel = Channel.CreateBounded<int>(
        new BoundedChannelOptions(1000)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = false
        });

    public ValueTask EnqueueAsync(int complaintId, CancellationToken cancellationToken = default) =>
        _channel.Writer.WriteAsync(complaintId, cancellationToken);

    public IAsyncEnumerable<int> DequeueAllAsync(CancellationToken cancellationToken) =>
        _channel.Reader.ReadAllAsync(cancellationToken);
}
