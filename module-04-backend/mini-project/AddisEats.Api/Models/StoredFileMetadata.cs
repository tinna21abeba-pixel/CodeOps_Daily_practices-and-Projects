namespace AddisEats.Api.Models;

public record StoredFileMetadata(
    string StorageKey,
    string StoredFileName,
    string OriginalFileName,
    string ContentType,
    long SizeBytes,
    DateTime UploadedAtUtc);
