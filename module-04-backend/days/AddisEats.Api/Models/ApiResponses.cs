namespace AddisEats.Api.Models;

public record PaymentResponse(string Provider, string Result);

public record HealthCheckResponse(DateTime FirstInstance, DateTime SecondInstance);

public record ConcurrencyCheckResponse(
    Guid MiddlewareInstanceId,
    Guid ControllerInstanceId,
    string? RequestedTag,
    string? TagOnEntry,
    string? TagAfterDelay);

public record ProtectedHealthResponse(string? User, bool Authenticated);

public record StoredFileMetadata(
    string StorageKey,
    string StoredFileName,
    string OriginalFileName,
    string ContentType,
    long SizeBytes,
    DateTime UploadedAtUtc);

public record FileUploadResponse(
    int TargetId,
    string StoredFileName,
    string OriginalFileName,
    string ContentType,
    long SizeBytes,
    string Location);
