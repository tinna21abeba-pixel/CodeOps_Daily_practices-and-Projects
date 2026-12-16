namespace AddisEats.Api.Services.AI;

using System.Text.Json;
using System.Text.Json.Serialization;
using AddisEats.Api.Models;

public static class ClassificationValidator
{
    private const int MaxRawResponseLength = 2000;
    private const double MinimumConfidenceThreshold = 0.3;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        MaxDepth = 8
    };

    public static Classification ValidateAndCoerce(
        string? rawContent,
        int promptTokens = 0,
        int completionTokens = 0)
    {
        if (string.IsNullOrWhiteSpace(rawContent) || rawContent.Length > MaxRawResponseLength)
        {
            return CoercedOther(0.0, promptTokens, completionTokens);
        }

        var cleaned = StripMarkdownCodeFences(rawContent.Trim());
        if (!cleaned.StartsWith('{') || !cleaned.EndsWith('}'))
        {
            return CoercedOther(0.0, promptTokens, completionTokens);
        }

        AiClassificationPayload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<AiClassificationPayload>(cleaned, SerializerOptions);
        }
        catch (JsonException)
        {
            return CoercedOther(0.0, promptTokens, completionTokens);
        }

        if (payload is null || string.IsNullOrWhiteSpace(payload.Category))
        {
            return CoercedOther(0.0, promptTokens, completionTokens);
        }

        var rawCategory = payload.Category.Trim();
        if (int.TryParse(rawCategory, out _) ||
            !Enum.TryParse<ComplaintCategory>(rawCategory, ignoreCase: true, out var category) ||
            !Enum.IsDefined(category))
        {
            return CoercedOther(0.0, promptTokens, completionTokens);
        }

        if (!payload.Confidence.HasValue ||
            !double.IsFinite(payload.Confidence.Value) ||
            payload.Confidence.Value < 0.0 ||
            payload.Confidence.Value > 1.0)
        {
            return CoercedOther(0.0, promptTokens, completionTokens);
        }

        if (payload.Confidence.Value < MinimumConfidenceThreshold)
        {
            return CoercedOther(payload.Confidence.Value, promptTokens, completionTokens);
        }

        return new Classification(
            category,
            payload.Confidence.Value,
            CoercedToOther: false,
            promptTokens,
            completionTokens);
    }

    private static Classification CoercedOther(double confidence, int promptTokens, int completionTokens) =>
        new(ComplaintCategory.Other, confidence, CoercedToOther: true, promptTokens, completionTokens);

    private static string StripMarkdownCodeFences(string text)
    {
        if (!text.StartsWith("```", StringComparison.Ordinal))
        {
            return text;
        }

        var firstNewLine = text.IndexOf('\n');
        var lastFence = text.LastIndexOf("```", StringComparison.Ordinal);
        if (firstNewLine < 0 || lastFence <= firstNewLine)
        {
            return text;
        }

        return text[(firstNewLine + 1)..lastFence].Trim();
    }

    private sealed class AiClassificationPayload
    {
        [JsonPropertyName("category")]
        public string? Category { get; set; }

        [JsonPropertyName("confidence")]
        public double? Confidence { get; set; }
    }
}
