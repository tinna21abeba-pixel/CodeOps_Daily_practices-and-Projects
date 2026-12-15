namespace AddisEats.Api.Services;

public sealed class RequestCounter : IRequestCounter
{
    private int _count;

    public int Count => Volatile.Read(ref _count);

    public int Increment()
    {
        return Interlocked.Increment(ref _count);
    }

    public void Reset()
    {
        Interlocked.Exchange(ref _count, 0);
    }
}
