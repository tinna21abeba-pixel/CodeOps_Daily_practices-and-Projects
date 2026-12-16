namespace AddisEats.Api.Models;

public enum ComplaintCategory
{
    LateDelivery,
    MissingItems,
    WrongOrder,
    FoodQuality,
    PaymentIssue,
    DriverConduct,
    Other
}

public sealed record Classification(
    ComplaintCategory Category,
    double Confidence,
    bool CoercedToOther,
    int PromptTokens,
    int CompletionTokens);
