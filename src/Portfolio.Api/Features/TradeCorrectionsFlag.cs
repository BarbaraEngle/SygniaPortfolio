using Microsoft.FeatureManagement;
using Portfolio.Application.Abstractions;

namespace Portfolio.Api.Features;

/// <summary>
/// Reads the flag through Microsoft.FeatureManagement on every call, so a configuration change applies
/// without a restart.
/// </summary>
internal sealed class TradeCorrectionsFlag(IFeatureManager features) : ITradeCorrectionsFlag
{
    public const string Name = "TradeCorrections";

    public Task<bool> IsEnabledAsync() => features.IsEnabledAsync(Name);
}
