namespace AddisEats.Api.Services;

using System.Collections.Concurrent;

public class InMemoryEmailIdempotencyStore : IEmailIdempotencyStore
{
    private enum EntryState
    {
        InProgress,
        Sent
    }

    private readonly ConcurrentDictionary<string, EntryState> _entries = new(StringComparer.Ordinal);

    public bool IsSent(string idempotencyKey)
    {
        return _entries.TryGetValue(idempotencyKey, out var state) && state == EntryState.Sent;
    }

    public bool TryBegin(string idempotencyKey)
    {
        return _entries.TryAdd(idempotencyKey, EntryState.InProgress);
    }

    public void MarkSent(string idempotencyKey)
    {
        _entries[idempotencyKey] = EntryState.Sent;
    }

    public void Release(string idempotencyKey)
    {
        _entries.TryRemove(new KeyValuePair<string, EntryState>(idempotencyKey, EntryState.InProgress));
    }
}
