using Portfolio.Domain.Entities;

namespace Portfolio.Application.Abstractions;

/// <summary>Reads reference data, which is owned elsewhere.</summary>
public interface IReferenceDataReader
{
    Task<Account?> FindAccountAsync(string accountId, CancellationToken cancellationToken);

    Task<Instrument?> FindInstrumentAsync(string isin, CancellationToken cancellationToken);
}
