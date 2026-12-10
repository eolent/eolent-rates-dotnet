using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Eolent.Kernel.Jobs;
using Eolent.Rates.Application;
using Eolent.Rates.Contracts;

namespace Eolent.Rates.Infrastructure;

/// <summary>
/// The daily list of the Czech National Bank: plain text, line 1 <c>08 Dec 2026 #235</c>, line 2 <c>Country|Currency|Amount|Code|Rate</c>, then one row per currency. A date with no fixing answers the previous list.
/// Source: the CNB.
/// </summary>
public sealed class CnbRatesProvider : IRatesProvider
{
    /// <summary>The setting with the base address (PRD S2).</summary>
    public const string BaseAddressSetting = "Rates.Cnb.BaseAddress";

    private const string Path = "en/financial-markets/foreign-exchange-market/central-bank-exchange-rate-fixing/central-bank-exchange-rate-fixing/daily.txt";
    private static readonly IWorkingDayCalendar Calendar = WorkingDayCalendars.BuiltIn(WorkingDayCalendars.Czechia)!;
    private readonly HttpClient _client;

    /// <summary>Creates the client.</summary>
    public CnbRatesProvider(HttpClient client) => _client = client;

    /// <inheritdoc />
    public string Source => RateSources.Cnb;

    /// <inheritdoc />
    public TimeZoneInfo TimeZone { get; } = TimeZoneInfo.FindSystemTimeZoneById("Europe/Prague");

    /// <inheritdoc />
    public bool IsPublicationDay(DateOnly day) => Calendar.IsWorkingDay(day);

    /// <inheritdoc />
    public async Task<string> FetchAsync(DateOnly requested, CancellationToken cancellationToken)
    {
        var date = requested.ToString("dd'.'MM'.'yyyy", CultureInfo.InvariantCulture);
        using var response = await _client.GetAsync(new Uri($"{Path}?date={date}", UriKind.Relative), cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public PublishedList Parse(string body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var lines = body.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length < 3 || lines[0].Length < 11 || !DateOnly.TryParseExact(lines[0][..11], "dd MMM yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            || lines[1] != "Country|Currency|Amount|Code|Rate")
        {
            throw new RatesFormatException("The answer of cnb is not its daily list: the first two lines are not a date and the column names.");
        }

        var rates = new List<PublishedRate>(lines.Length - 2);
        for (var i = 2; i < lines.Length; i++)
        {
            var fields = lines[i].Split('|');
            if (fields.Length != 5
                || !int.TryParse(fields[2], NumberStyles.None, CultureInfo.InvariantCulture, out var amount)
                || !decimal.TryParse(fields[4], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var rate))
            {
                throw new RatesFormatException($"Line {i + 1} of the cnb list is not a row of it.");
            }

            rates.Add(RateRules.Check(Source, fields[3], amount, rate));
        }

        return RateRules.List(Source, date, rates);
    }
}
