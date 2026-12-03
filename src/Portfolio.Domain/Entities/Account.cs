namespace Portfolio.Domain.Entities;

public class Account
{
    /// <summary>Natural key from the upstream feed, e.g. ACC-001.</summary>
    public required string AccountId { get; set; }

    public required string Name { get; set; }

    public required string BaseCurrency { get; set; }
}
