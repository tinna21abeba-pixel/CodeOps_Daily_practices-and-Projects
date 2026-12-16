namespace AddisEats.Api.Models;

public sealed class EmailOptions
{
    public const string SectionName = "Email";

    public string OutboxPath { get; set; } = "outbox";
    public string FromName { get; set; } = "Addis Eats";
    public string FromAddress { get; set; } = "no-reply@addiseats.et";
    public int MaxRetryAttempts { get; set; } = 3;
    public int InitialBackoffMs { get; set; } = 100;
    public int SimulateTimeoutsBeforeSuccess { get; set; } = 0;
}
