using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Eolent.Kernel.Identifiers;
using Eolent.Kernel.Persistence;
using Eolent.Kernel.Settings;
using Eolent.Rates.Domain;

namespace Eolent.Rates.Application;

/// <summary>Loads the list of one source for one day into the current tenant (PRD L1 to L8).</summary>
public sealed class RatesLoader
{
    private readonly ISettings _settings;
    private readonly IFetchedFiles _files;
    private readonly IExchangeRateStore _store;
    private readonly IUnitOfWork _unit;
    private readonly IIdGenerator _ids;
    private readonly TimeProvider _time;

    /// <summary>Creates the loader.</summary>
    public RatesLoader(ISettings settings, IFetchedFiles files, IExchangeRateStore store, IUnitOfWork unit, IIdGenerator ids, TimeProvider time)
    {
        _settings = settings;
        _files = files;
        _store = store;
        _unit = unit;
        _ids = ids;
        _time = time;
    }

    /// <summary>
    /// Loads the list of <paramref name="requested"/>. A tenant that does not use the source gets nothing, and so does a day on which the source does not publish. On a day it publishes, a list of another date means
    /// "not published yet" and throws, with nothing changed.
    /// </summary>
    /// <exception cref="RatesNotPublishedException">The list of a publication day is not there yet.</exception>
    /// <exception cref="RatesFormatException">The answer is not a list.</exception>
    public async Task LoadAsync(IRatesProvider provider, DateOnly requested, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(provider);
        var sources = await SourceSetting.ReadAsync(_settings, cancellationToken).ConfigureAwait(false);
        if (!sources.Contains(provider.Source))
        {
            return;
        }

        var publicationDay = provider.IsPublicationDay(requested);

        // Only a published file is kept: the list of the requested day, or, on a day without a publication, the earlier list that answers it. A body that cannot be read is never kept (the parse throws).
        var body = await _files.GetOrFetchAsync(
            provider.Source,
            requested,
            token => provider.FetchAsync(requested, token),
            fetched => provider.Parse(fetched).Date == requested || !publicationDay,
            cancellationToken).ConfigureAwait(false);

        var list = provider.Parse(body);
        if (list.Date != requested)
        {
            if (publicationDay)
            {
                throw new RatesNotPublishedException($"The list of {requested:yyyy-MM-dd} of {provider.Source} is not published yet: the answer is dated {list.Date:yyyy-MM-dd}.");
            }

            return;
        }

        await UpsertAsync(provider.Source, list, cancellationToken).ConfigureAwait(false);
    }

    // By the natural key (PRD L3): a row that already says the same is not touched, so a second load writes nothing and audits nothing.
    private async Task UpsertAsync(string source, PublishedList list, CancellationToken cancellationToken)
    {
        var known = (await _store.ListOfAsync(source, list.Date, cancellationToken).ConfigureAwait(false)).ToDictionary(static r => r.Currency, StringComparer.Ordinal);
        var now = _time.GetUtcNow();
        foreach (var published in list.Rates)
        {
            if (!known.TryGetValue(published.Currency, out var row))
            {
                _store.Add(new ExchangeRate
                {
                    Id = _ids.NewId(),
                    Date = list.Date,
                    Source = source,
                    Currency = published.Currency,
                    Amount = published.Amount,
                    Rate = published.Rate,
                    CreatedAt = now,
                    UpdatedAt = now,
                });
            }
            else if (row.Amount != published.Amount || row.Rate != published.Rate)
            {
                row.Amount = published.Amount;
                row.Rate = published.Rate;
                row.UpdatedAt = now;
            }
        }

        await _unit.CommitAsync(cancellationToken).ConfigureAwait(false);
    }
}
