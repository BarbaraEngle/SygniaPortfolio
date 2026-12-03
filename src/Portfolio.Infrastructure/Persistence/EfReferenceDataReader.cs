using Microsoft.EntityFrameworkCore;
using Portfolio.Application.Abstractions;
using Portfolio.Domain.Entities;

namespace Portfolio.Infrastructure.Persistence;

internal sealed class EfReferenceDataReader(PortfolioDbContext db) : IReferenceDataReader
{
    public Task<Account?> FindAccountAsync(string accountId, CancellationToken cancellationToken) =>
        db.Accounts.AsNoTracking().SingleOrDefaultAsync(a => a.AccountId == accountId, cancellationToken);

    public Task<Instrument?> FindInstrumentAsync(string isin, CancellationToken cancellationToken) =>
        db.Instruments.AsNoTracking().SingleOrDefaultAsync(i => i.Isin == isin, cancellationToken);
}
