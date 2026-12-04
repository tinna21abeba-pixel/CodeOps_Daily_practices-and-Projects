namespace AddisEats.Api.Validation;

using AddisEats.Api.Common;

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
}

public record ValidatedImageUpload(string Extension, string ContentType);
