using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Eolent.Kernel.Data;
using Eolent.Rates.Application;
using Eolent.Rates.Domain;
using Microsoft.EntityFrameworkCore;

namespace Eolent.Rates.Infrastructure;

/// <summary>Reads and adds rates through the application's context: the tenant filter of the data layer decides what exists.</summary>
public sealed class EfExchangeRateStore : IExchangeRateStore
{
    private readonly EolentDbContext _context;

    /// <summary>Creates the store; it lives as long as the request or the run.</summary>
    public EfExchangeRateStore(EolentDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
    }

    private DbSet<ExchangeRate> Rates => _context.Set<ExchangeRate>();

    /// <inheritdoc />
    public async Task<IReadOnlyList<ExchangeRate>> ListOfAsync(string source, DateOnly day, CancellationToken cancellationToken)
        => await Rates.Where(r => r.Source == source && r.Date == day).ToListAsync(cancellationToken).ConfigureAwait(false);

    /// <inheritdoc />
    public void Add(ExchangeRate rate)
    {
        ArgumentNullException.ThrowIfNull(rate);
        Rates.Add(rate);
    }

    /// <inheritdoc />
    public Task<ExchangeRate?> OnOrBeforeAsync(string source, string currency, DateOnly day, CancellationToken cancellationToken)
        => Rates.AsNoTracking().Where(r => r.Source == source && r.Currency == currency && r.Date <= day).OrderByDescending(static r => r.Date).FirstOrDefaultAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<RatePage> ListAsync(RateFilter filter, bool descending, RatePosition? after, int limit, CancellationToken cancellationToken)
    {
        var query = Filtered(filter);
        if (after is not null)
        {
            var (date, source, currency) = (after.Date, after.Source, after.Currency);
#pragma warning disable CA1309, CA1310 // string.Compare is what EF translates to the database's comparison; the overloads with a StringComparison do not translate.
            query = descending
                ? query.Where(r => r.Date < date || (r.Date == date && (string.Compare(r.Source, source) > 0 || (r.Source == source && string.Compare(r.Currency, currency) > 0))))
                : query.Where(r => r.Date > date || (r.Date == date && (string.Compare(r.Source, source) > 0 || (r.Source == source && string.Compare(r.Currency, currency) > 0))));
#pragma warning restore CA1309, CA1310
        }

        var ordered = descending ? query.OrderByDescending(static r => r.Date) : query.OrderBy(static r => r.Date);
        var rows = await ordered.ThenBy(static r => r.Source).ThenBy(static r => r.Currency).Take(limit + 1).ToListAsync(cancellationToken).ConfigureAwait(false);
        return new RatePage(rows.Take(limit).ToList(), rows.Count > limit);
    }

    /// <inheritdoc />
    public Task<int> CountAsync(RateFilter filter, CancellationToken cancellationToken) => Filtered(filter).CountAsync(cancellationToken);

    private IQueryable<ExchangeRate> Filtered(RateFilter filter)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var query = Rates.AsNoTracking();
        if (filter.Dates.Count > 0)
        {
            var dates = filter.Dates.ToList();
            query = query.Where(r => dates.Contains(r.Date));
        }

        if (filter.Sources.Count > 0)
        {
            var sources = filter.Sources.ToList();
            query = query.Where(r => sources.Contains(r.Source));
        }

        if (filter.Currencies.Count > 0)
        {
            var currencies = filter.Currencies.ToList();
            query = query.Where(r => currencies.Contains(r.Currency));
        }

        return query;
    }
}
