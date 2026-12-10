using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;
using Eolent.Rates.Application;
using Eolent.Rates.Contracts;

namespace Eolent.Rates.Infrastructure;

/// <summary>
/// The euro reference rates of the European Central Bank: XML with <c>Cube time='2026-12-08'</c> around <c>Cube currency rate</c> entries, units of the currency per 1 EUR. Only the latest list is served.
/// Source: European Central Bank; rates are for information, not for transactions.
/// </summary>
public sealed class EcbRatesProvider : IRatesProvider
{
    /// <summary>The setting with the base address (PRD S2).</summary>
    public const string BaseAddressSetting = "Rates.Ecb.BaseAddress";

    private const string Path = "stats/eurofxref/eurofxref-daily.xml";
    private static readonly XNamespace Namespace = "http://www.ecb.int/vocabulary/2002-08-01/eurofxref";
    private static readonly TargetDaysCalendar Calendar = new();
    private readonly HttpClient _client;

    /// <summary>Creates the client.</summary>
    public EcbRatesProvider(HttpClient client) => _client = client;

    /// <inheritdoc />
    public string Source => RateSources.Ecb;

    /// <inheritdoc />
    public TimeZoneInfo TimeZone { get; } = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

    /// <inheritdoc />
    public bool IsPublicationDay(DateOnly day) => Calendar.IsWorkingDay(day);

    /// <inheritdoc />
    public async Task<string> FetchAsync(DateOnly requested, CancellationToken cancellationToken)
    {
        using var response = await _client.GetAsync(new Uri(Path, UriKind.Relative), cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public PublishedList Parse(string body)
    {
        ArgumentNullException.ThrowIfNull(body);
        XDocument document;
        try
        {
            document = XDocument.Parse(body);
        }
        catch (XmlException exception)
        {
            throw new RatesFormatException("The answer of ecb is not XML.", exception);
        }

        var days = document.Descendants(Namespace + "Cube").Where(static c => c.Attribute("time") is not null).ToList();
        if (days.Count != 1 || !DateOnly.TryParseExact(days[0].Attribute("time")!.Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            throw new RatesFormatException("The answer of ecb is not its daily list: it does not hold one dated list.");
        }

        var rates = new List<PublishedRate>();
        foreach (var entry in days[0].Elements(Namespace + "Cube"))
        {
            if (!decimal.TryParse(entry.Attribute("rate")?.Value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var rate))
            {
                throw new RatesFormatException("An entry of the ecb list has no rate.");
            }

            rates.Add(RateRules.Check(Source, entry.Attribute("currency")?.Value ?? string.Empty, 1, rate));
        }

        return RateRules.List(Source, date, rates);
    }
}
