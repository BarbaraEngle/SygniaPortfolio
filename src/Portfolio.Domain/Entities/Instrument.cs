namespace Portfolio.Domain.Entities;

public class Instrument
{
    public int InstrumentId { get; set; }

    /// <summary>Natural key from the upstream feed.</summary>
    public required string Isin { get; set; }

    public required string Symbol { get; set; }

    public required string Currency { get; set; }
}
