using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Eolent.Kernel.Settings;
using Eolent.Rates.Contracts;
using Eolent.Rates.Domain;

namespace Eolent.Rates.Application;

/// <summary>Reading the rates of the current tenant (PRD Q1 to Q3).</summary>
public sealed class ExchangeRateService : IExchangeRateLookup
{
    private readonly IExchangeRateStore _store;
    private readonly ISettings _settings;

    /// <summary>Creates the service.</summary>
    public ExchangeRateService(IExchangeRateStore store, ISettings settings)
    {
        _store = store;
        _settings = settings;
    }

    /// <summary>A page of the list.</summary>
    public Task<RatePage> ListAsync(RateFilter filter, bool descending, RatePosition? after, int limit, CancellationToken cancellationToken)
        => _store.ListAsync(filter, descending, after, limit, cancellationToken);

    /// <summary>How many rows pass the filter.</summary>
    public Task<int> CountAsync(RateFilter filter, CancellationToken cancellationToken) => _store.CountAsync(filter, cancellationToken);

    /// <summary>The row that answers "the rate of this currency on this date", or null.</summary>
    public async Task<ExchangeRate?> FindRowAsync(DateOnly date, string currency, string? source, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(currency);
        if (source is not null && !RateSources.All.Contains(source))
        {
            throw new ArgumentException($"\"{source}\" is not a source of exchange rates.", nameof(source));
        }

        if (source is null)
        {
            var configured = await SourceSetting.ReadAsync(_settings, cancellationToken).ConfigureAwait(false);
            if (configured.Count == 0)
            {
                return null;
            }

            source = configured[0];
        }

        return await _store.OnOrBeforeAsync(source, currency.ToUpperInvariant(), date, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<ExchangeRateInfo?> FindOnOrBeforeAsync(DateOnly day, string currency, string? source = null, CancellationToken cancellationToken = default)
        => await FindRowAsync(day, currency, source, cancellationToken).ConfigureAwait(false) is { } row
            ? new ExchangeRateInfo(row.Date, row.Source, row.Currency, row.Amount, row.Rate)
            : null;
}
