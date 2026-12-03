namespace Portfolio.Application.Abstractions;

/// <summary>The TradeCorrections feature flag. Controls applying corrections only.</summary>
public interface ITradeCorrectionsFlag
{
    Task<bool> IsEnabledAsync();
}
