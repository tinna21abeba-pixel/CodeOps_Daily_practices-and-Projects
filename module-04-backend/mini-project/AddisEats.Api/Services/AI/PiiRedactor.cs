namespace AddisEats.Api.Services.AI;

using System.Text.RegularExpressions;

public interface IPiiRedactor
{
    string Redact(string input);
    bool ContainsPersonalData(string input);
}

public sealed class PiiRedactor : IPiiRedactor
{
    private static readonly Regex EmailRegex = new(
        @"[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}",
        RegexOptions.Compiled);

    private static readonly Regex EthiopianPhoneRegex = new(
        @"(?:\+?251[\s\-]?(?:9|7)\d(?:[\s\-]?\d){7}|0(?:9|7)\d(?:[\s\-]?\d){7})",
        RegexOptions.Compiled);

    private static readonly Regex GeneralPhoneRegex = new(
        @"(?:\+\d{1,3}[\s\-]?\(?\d{2,4}\)?(?:[\s\-]?\d){6,10}|\b\d{3}[-.\s]\d{3}[-.\s]\d{4}\b)",
        RegexOptions.Compiled);

    private static readonly Regex CardNumberRegex = new(
        @"\b(?:\d[\s\-]?){13,19}\b",
        RegexOptions.Compiled);

    private static readonly Regex IpAddressRegex = new(
        @"\b(?:\d{1,3}\.){3}\d{1,3}\b",
        RegexOptions.Compiled);

    private static readonly Regex AddressRegex = new(
        @"\b(?:house\s*(?:no\.?|#)?\s*\d+|apt\.?\s*\d+|apartment\s*\d+|floor\s*\d+|room\s*\d+|kebele\s*\d+|woreda\s*\d+|subcity\s+[A-Za-z]+|(?:cameroon|bole|kazanchis|piassa|mexico|sarbet|cmc|ayat|gerji|lebu|megenagna|arada|kirkos|yeka)\s+(?:st(?:reet)?|rd|road|ave(?:nue)?|blvd)(?:\s*,?\s*(?:house|no\.?|#)?\s*\d+)?)\b",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex LongNumericIdRegex = new(
        @"\b\d{9,16}\b",
        RegexOptions.Compiled);

    private static readonly Regex LabeledNameRegex = new(
        @"(?i:\b(?:my name is|name:|customer:|driver:|courier:))\s+[A-Za-z][a-z'\-]+(?:\s+[A-Z][a-z'\-]+){0,2}",
        RegexOptions.Compiled);

    private static readonly Regex SelfIntroNameRegex = new(
        @"(?i:\b(?:i am|i'm))\s+[A-Z][a-z'\-]+(?:\s+[A-Z][a-z'\-]+){0,2}",
        RegexOptions.Compiled);

    private static readonly Regex MultiWhitespaceRegex = new(
        @"\s+",
        RegexOptions.Compiled);

    public string Redact(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return string.Empty;
        }

        var result = input;
        result = EmailRegex.Replace(result, "[EMAIL]");
        result = EthiopianPhoneRegex.Replace(result, "[PHONE]");
        result = GeneralPhoneRegex.Replace(result, "[PHONE]");
        result = CardNumberRegex.Replace(result, "[CARD]");
        result = IpAddressRegex.Replace(result, "[IP]");
        result = AddressRegex.Replace(result, "[ADDRESS]");
        result = LongNumericIdRegex.Replace(result, "[ID]");
        result = LabeledNameRegex.Replace(result, match =>
        {
            var colonOrSpaceIndex = match.Value.IndexOf(':');
            if (colonOrSpaceIndex >= 0)
            {
                return match.Value[..(colonOrSpaceIndex + 1)] + " [NAME]";
            }

            return "my name is [NAME]";
        });
        result = SelfIntroNameRegex.Replace(result, match =>
        {
            var spaceIndex = match.Value.LastIndexOf(' ');
            var firstPart = match.Value.StartsWith("i'm", StringComparison.OrdinalIgnoreCase)
                ? "I'm"
                : "I am";
            return spaceIndex >= 0 ? $"{firstPart} [NAME]" : "[NAME]";
        });

        return MultiWhitespaceRegex.Replace(result, " ").Trim();
    }

    public bool ContainsPersonalData(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        return EmailRegex.IsMatch(input)
            || EthiopianPhoneRegex.IsMatch(input)
            || GeneralPhoneRegex.IsMatch(input)
            || CardNumberRegex.IsMatch(input)
            || IpAddressRegex.IsMatch(input)
            || AddressRegex.IsMatch(input)
            || LongNumericIdRegex.IsMatch(input);
    }
}
