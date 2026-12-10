using System;
using System.Collections.Generic;
using System.Linq;
using Eolent.Rates.Application;

namespace Eolent.Rates.Infrastructure;

// What every list must satisfy before a row of it is stored: a value that would be changed by the columns is refused, never rounded.
internal static class RateRules
{
    public static PublishedRate Check(string source, string currency, int amount, decimal rate)
        => currency.Length == 3 && currency.All(char.IsAsciiLetterUpper) && amount > 0 && rate > 0 && rate == decimal.Round(rate, 6) && rate < 1_000_000_000_000m
            ? new PublishedRate(currency, amount, rate)
            : throw new RatesFormatException($"The {source} list holds a row that is not a rate (currency \"{(currency.Length > 3 ? currency[..3] : currency)}\").");

    public static PublishedList List(string source, DateOnly date, List<PublishedRate> rates)
        => rates.Count > 0 && rates.Select(static r => r.Currency).Distinct(StringComparer.Ordinal).Count() == rates.Count
            ? new PublishedList(date, rates)
            : throw new RatesFormatException($"The {source} list is empty or names a currency twice.");
}
