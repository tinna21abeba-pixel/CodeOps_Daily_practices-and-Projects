namespace AddisEats.Api.Common;

public record Error(string Code, string Message, int StatusCode = 400)
{
    public static readonly Error None = new(string.Empty, string.Empty, 200);

    public static Error ValidationFailed(string detail = "One or more fields in your request are invalid. Please check your submission and try again.") =>
        new("VALIDATION_FAILED", detail, 400);

    public static Error UnknownQueryParameter(string detail) =>
        new("UNKNOWN_QUERY_PARAMETER", detail, 400);

    public static Error Unauthorized(string detail = "You must be signed in to perform this request.") =>
        new("UNAUTHORIZED", detail, 401);

    public static Error PaymentDeclined(string detail = "Your payment was declined by the provider. Please verify your balance and retry.") =>
        new("PAYMENT_DECLINED", detail, 402);

    public static Error PermissionDenied(string detail = "You do not have permission to perform this action.") =>
        new("PERMISSION_DENIED", detail, 403);

    public static Error RestaurantNotFound(int id) =>
        new("RESTAURANT_NOT_FOUND", $"The requested restaurant with ID {id} could not be found.", 404);

    public static Error OrderNotFound(int id) =>
        new("ORDER_NOT_FOUND", $"The requested order with ID {id} could not be found.", 404);

    public static Error MenuItemNotFound(int id) =>
        new("MENU_ITEM_NOT_FOUND", $"The requested menu item with ID {id} could not be found.", 404);

    public static Error OrderAlreadyDelivered(int id) =>
        new("ORDER_ALREADY_DELIVERED", $"Order {id} has already been delivered and can no longer be modified or cancelled.", 409);

    public static Error RestaurantClosed(string name) =>
        new("RESTAURANT_CLOSED", $"Restaurant '{name}' is currently closed. Please place your order during operating hours.", 409);

    public static Error AmountInvalid(string detail) =>
        new("AMOUNT_INVALID", detail, 422);

    public static Error FileRequired(string detail = "An upload file is required.") =>
        new("FILE_REQUIRED", detail, 400);

    public static Error FileEmpty(string detail = "Uploaded file must not be empty.") =>
        new("FILE_EMPTY", detail, 400);

    public static Error FileTooLarge(long maxBytes) =>
        new("FILE_TOO_LARGE", $"Uploaded file exceeds the maximum allowed size of {maxBytes / (1024 * 1024)} MB.", 413);

    public static Error InvalidFileExtension(string extension) =>
        new("INVALID_FILE_EXTENSION", $"File extension '{extension}' is not allowed. Allowed extensions: .jpg, .jpeg, .png, .webp.", 400);

    public static Error InvalidContentType(string contentType) =>
        new("INVALID_CONTENT_TYPE", $"Declared content type '{contentType}' is not allowed or does not match the file extension.", 415);

    public static Error InvalidFileSignature() =>
        new("INVALID_FILE_SIGNATURE", "File signature bytes do not match the declared image format.", 400);

    public static Error FileNotFound(string detail = "The requested file could not be found.") =>
        new("FILE_NOT_FOUND", detail, 404);

    public static Error ComplaintNotFound(int id) =>
        new("COMPLAINT_NOT_FOUND", $"The requested complaint with ID {id} could not be found.", 404);

    public static Error AiFeatureDisabled(string detail = "AI complaint classification is currently disabled.") =>
        new("AI_FEATURE_DISABLED", detail, 503);

    public static Error AiNotConfigured(string detail = "AI classification service is not configured with an API key.") =>
        new("AI_NOT_CONFIGURED", detail, 503);

    public static Error AiTimeout(string detail = "The AI classification request exceeded the configured timeout.") =>
        new("AI_TIMEOUT", detail, 504);

    public static Error AiProviderError(string detail = "The AI provider returned an unsuccessful response.") =>
        new("AI_PROVIDER_ERROR", detail, 502);

    public static Error AiInvalidResponse(string detail = "The AI provider returned an unreadable response envelope.") =>
        new("AI_INVALID_RESPONSE", detail, 502);

    public static Error InternalServerError(string detail = "An unexpected error occurred on the server. Please contact support with the trace identifier.") =>
        new("INTERNAL_SERVER_ERROR", detail, 500);
}
