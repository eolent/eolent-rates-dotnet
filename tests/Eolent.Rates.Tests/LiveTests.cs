using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Eolent.Rates.Infrastructure;

namespace Eolent.Rates.Tests;

/// <summary>A test that calls the real services. It is skipped unless the environment variable <c>EOLENT_RATES_LIVE</c> is <c>1</c>; CI never sets it.</summary>
public sealed class LiveFactAttribute : FactAttribute
{
    public LiveFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("EOLENT_RATES_LIVE") != "1")
        {
            Skip = "Calls the real service: set EOLENT_RATES_LIVE=1 to run it by hand.";
        }
    }
}

/// <summary>The manual live check of a maintainer: <c>EOLENT_RATES_LIVE=1 dotnet test --filter Category=Live</c>.</summary>
[Trait("Category", "Live")]
public sealed class LiveTests
{
    [LiveFact]
    public async Task The_real_ČNB_file_still_parses()
    {
        using var client = new HttpClient { BaseAddress = new Uri("https://www.cnb.cz/") };
        var provider = new CnbRatesProvider(client);

        var list = provider.Parse(await provider.FetchAsync(DateOnly.FromDateTime(DateTime.UtcNow), CancellationToken.None));

        Assert.Contains(list.Rates, static r => r.Currency == "EUR");
    }

    [LiveFact]
    public async Task The_real_ECB_file_still_parses()
    {
        using var client = new HttpClient { BaseAddress = new Uri("https://www.ecb.europa.eu/") };
        var provider = new EcbRatesProvider(client);

        var list = provider.Parse(await provider.FetchAsync(DateOnly.FromDateTime(DateTime.UtcNow), CancellationToken.None));

        Assert.Contains(list.Rates, static r => r.Currency == "USD");
    }
}
