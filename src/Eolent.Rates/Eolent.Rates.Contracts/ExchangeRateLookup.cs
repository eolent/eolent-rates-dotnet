using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Eolent.Rates.Contracts;

/// <summary>The ids of the sources (PRD section 3).</summary>
public static class RateSources
{
    /// <summary>The daily list of the Czech National Bank, in CZK per <c>amount</c> units of the currency.</summary>
    public const string Cnb = "cnb";

    /// <summary>The euro reference rates of the European Central Bank, units of the currency per 1 EUR.</summary>
    public const string Ecb = "ecb";

    /// <summary>All of them.</summary>
    public static IReadOnlyList<string> All { get; } = [Cnb, Ecb];
}

/// <summary>A published rate.</summary>
/// <param name="Date">The publication date of the list it comes from.</param>
/// <param name="Source">The source.</param>
/// <param name="Currency">ISO 4217.</param>
/// <param name="Amount">The units the rate is for, as published.</param>
/// <param name="Rate">The rate, as published.</param>
public sealed record ExchangeRateInfo(DateOnly Date, string Source, string Currency, int Amount, decimal Rate);

/// <summary>How another module asks for a rate (PRD Q3). It never reads the tables of Rates.</summary>
public interface IExchangeRateLookup
{
    /// <summary>
    /// The last rate of <paramref name="currency"/> published on or before <paramref name="day"/> in the current tenant, or null when there is none (PRD Q2). Without
    /// <paramref name="source"/> the first source of the tenant's setting <c>Rates.Sources</c> answers; when the setting lists none, or names an id that is not a source, the answer is null (no rate), not an exception.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="source"/> is not a source of the module.</exception>
    Task<ExchangeRateInfo?> FindOnOrBeforeAsync(DateOnly day, string currency, string? source = null, CancellationToken cancellationToken = default);
}
