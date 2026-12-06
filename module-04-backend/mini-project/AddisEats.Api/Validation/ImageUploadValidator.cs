namespace AddisEats.Api.Validation;

using AddisEats.Api.Common;
using AddisEats.Api.Models;
using AddisEats.Api.Services;

public static class ImageUploadValidator
{
    public const long MaxImageBytes = 5 * 1024 * 1024;

    private static readonly Dictionary<string, string> AllowedExtensionsToContentType = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png",
        [".webp"] = "image/webp"
    };

    public static Result<ValidatedImageUpload> ValidateMetadata(IFormFile? file)
    {
        if (file is null)
        {
            return Result<ValidatedImageUpload>.Failure(Error.FileRequired());
        }

        if (file.Length <= 0)
        {
            return Result<ValidatedImageUpload>.Failure(Error.FileEmpty());
        }

        if (file.Length > MaxImageBytes)
        {
            return Result<ValidatedImageUpload>.Failure(Error.FileTooLarge(MaxImageBytes));
        }

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (string.IsNullOrEmpty(extension) || !AllowedExtensionsToContentType.TryGetValue(extension, out var expectedContentType))
        {
            return Result<ValidatedImageUpload>.Failure(Error.InvalidFileExtension(extension));
        }

        if (string.IsNullOrWhiteSpace(file.ContentType) ||
            !file.ContentType.Equals(expectedContentType, StringComparison.OrdinalIgnoreCase))
        {
            return Result<ValidatedImageUpload>.Failure(Error.InvalidContentType(file.ContentType ?? string.Empty));
        }

        return Result<ValidatedImageUpload>.Success(new ValidatedImageUpload(extension, expectedContentType));
    }

    public static async Task<Result<bool>> ValidateSignatureAsync(
        Stream stream,
        string extension,
        CancellationToken cancellationToken = default)
    {
        var valid = await HasValidSignatureAsync(stream, extension, cancellationToken);
        if (stream.CanSeek)
        {
            stream.Position = 0;
        }

        return valid
            ? Result<bool>.Success(true)
            : Result<bool>.Failure(Error.InvalidFileSignature());
    }

    public static async Task<Result<StoredFileMetadata>> ValidateAndSaveAsync(
        IFormFile? file,
        string directory,
        IFileStorage fileStorage,
        string? previousStorageKey = null,
        CancellationToken cancellationToken = default)
    {
        var validation = ValidateMetadata(file);
        if (validation.IsFailure)
        {
            return Result<StoredFileMetadata>.Failure(validation.Error);
        }

        var validated = validation.Value!;
        await using var stream = file!.OpenReadStream();
        var signatureResult = await ValidateSignatureAsync(stream, validated.Extension, cancellationToken);
        if (signatureResult.IsFailure)
        {
            return Result<StoredFileMetadata>.Failure(signatureResult.Error);
        }

        if (stream.CanSeek)
        {
            stream.Position = 0;
        }

        var storedFileName = $"{Guid.NewGuid():N}{validated.Extension}";
        var storageKey = $"{directory}/{storedFileName}";
        var originalFileName = Path.GetFileName(file.FileName.Replace('\\', '/'));

        await fileStorage.SaveAsync(storageKey, stream, cancellationToken);

        if (!string.IsNullOrWhiteSpace(previousStorageKey) &&
            !previousStorageKey.Equals(storageKey, StringComparison.Ordinal))
        {
            await fileStorage.DeleteAsync(previousStorageKey, cancellationToken);
        }

        return Result<StoredFileMetadata>.Success(new StoredFileMetadata(
            storageKey,
            storedFileName,
            originalFileName,
            validated.ContentType,
            file.Length,
            DateTime.UtcNow));
    }

    public static async Task<bool> HasValidSignatureAsync(
        Stream stream,
        string extension,
        CancellationToken cancellationToken = default)
    {
        var header = new byte[12];
        var totalRead = 0;

        while (totalRead < header.Length)
        {
            var read = await stream.ReadAsync(header.AsMemory(totalRead, header.Length - totalRead), cancellationToken);
            if (read == 0)
            {
                break;
            }

            totalRead += read;
        }

        return extension.ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => totalRead >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
            ".png" => totalRead >= 8 &&
                      header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47 &&
                      header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A,
            ".webp" => totalRead >= 12 &&
                       header[0] == 0x52 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x46 &&
                       header[8] == 0x57 && header[9] == 0x45 && header[10] == 0x42 && header[11] == 0x50,
            _ => false
        };
    }
}

public record ValidatedImageUpload(string Extension, string ContentType);
