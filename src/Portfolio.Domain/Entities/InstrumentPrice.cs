namespace Portfolio.Domain.Entities;

/// <summary>Market price of an instrument on a given date.</summary>
public class InstrumentPrice
{
    public int InstrumentId { get; set; }

    public DateOnly PriceDate { get; set; }

    public decimal Price { get; set; }

    public Instrument Instrument { get; set; } = null!;
}
