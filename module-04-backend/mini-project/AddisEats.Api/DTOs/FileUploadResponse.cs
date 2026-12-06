namespace AddisEats.Api.DTOs;

public record FileUploadResponse(
    int TargetId,
    string StoredFileName,
    string OriginalFileName,
    string ContentType,
    long SizeBytes,
    string Location);
