namespace AddisEats.Api.Services;

/// <summary>
/// Thread-safe singleton request counter for concurrency verification.
/// </summary>
public interface IRequestCounter
{
    int Count { get; }
    int Increment();
    void Reset();
}
