namespace AddisEats.Api.Models;

public sealed class AiOptions
{
    public const string SectionName = "Ai";

    public bool Enabled { get; set; } = true;
    public string BaseUrl { get; set; } = "https://api.openai.com/v1/";
    public string Model { get; set; } = "gpt-4o-mini";
    public string ApiKey { get; set; } = string.Empty;
    public int TimeoutSeconds { get; set; } = 10;
    public double Temperature { get; set; } = 0.0;
    public int MaxTokens { get; set; } = 64;
    public int MaxInputCharacters { get; set; } = 1000;
    public int CacheMinutes { get; set; } = 60;
}
