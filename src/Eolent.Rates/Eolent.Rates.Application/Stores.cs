using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Eolent.Rates.Domain;

namespace Eolent.Rates.Application;

/// <summary>The cache of fetched files, shared by all tenants (PRD L7): public files only, no tenant data.</summary>
public interface IFetchedFiles
{
    /// <summary>
    /// The stored body of (<paramref name="source"/>, <paramref name="requested"/>), or else what <paramref name="fetch"/> returns, which is stored when <c>keep</c> says so. Concurrent first fetches of one key do not
    /// fail: the loser of the insert answers the stored body.
    /// </summary>
    Task<string> GetOrFetchAsync(string source, DateOnly requested, Func<CancellationToken, Task<string>> fetch, Func<string, bool> keep, CancellationToken cancellationToken);
}

/// <summary>The order and the position of a page of the list.</summary>
/// <param name="Date">The date of the last item of the page before.</param>
/// <param name="Source">Its source.</param>
/// <param name="Currency">Its currency.</param>
public sealed record RatePosition(DateOnly Date, string Source, string Currency);

/// <summary>What the list is narrowed to; an empty collection narrows nothing.</summary>
public sealed record RateFilter(IReadOnlyCollection<DateOnly> Dates, IReadOnlyCollection<string> Sources, IReadOnlyCollection<string> Currencies);

/// <summary>A page of rates.</summary>
public sealed record RatePage(IReadOnlyList<ExchangeRate> Items, bool HasMore);

/// <summary>The rates of the current tenant.</summary>
public interface IExchangeRateStore
{
    /// <summary>The rows of one list, tracked, so that a change is saved.</summary>
    Task<IReadOnlyList<ExchangeRate>> ListOfAsync(string source, DateOnly day, CancellationToken cancellationToken);

    /// <summary>Adds a row.</summary>
    void Add(ExchangeRate rate);

    /// <summary>The row of the greatest date that is not after <paramref name="day"/>, or null.</summary>
    Task<ExchangeRate?> OnOrBeforeAsync(string source, string currency, DateOnly day, CancellationToken cancellationToken);

    /// <summary>A page ordered by date (newest first when <paramref name="descending"/>), then source, then currency.</summary>
    Task<RatePage> ListAsync(RateFilter filter, bool descending, RatePosition? after, int limit, CancellationToken cancellationToken);

    /// <summary>How many rows pass the filter.</summary>
    Task<int> CountAsync(RateFilter filter, CancellationToken cancellationToken);
}
