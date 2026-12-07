namespace AddisEats.Api.Services;

public interface IEmailIdempotencyStore
{
    bool IsSent(string idempotencyKey);
    bool TryBegin(string idempotencyKey);
    void MarkSent(string idempotencyKey);
    void Release(string idempotencyKey);
}
