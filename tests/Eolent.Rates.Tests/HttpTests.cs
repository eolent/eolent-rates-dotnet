using System;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Eolent.Kernel.Tenants;
using Eolent.Rates.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace Eolent.Rates.Tests;

/// <summary>Reading over HTTP and through the Contracts (PRD Q1 to Q3).</summary>
public sealed class HttpTests
{
    private static async Task<RatesHost> LoadedAsync()
    {
        var host = new RatesHost();
        await host.SetAsync("Rates.Sources", "cnb,ecb", RatesHost.TenantA);
        host.Bank.AnswersCnbRecordings();
        await host.LoadCnbAsync("2026-11-30");
        await host.LoadCnbAsync("2026-12-01");
        host.Bank.Answers(Bank.Recorded("ecb/2026-12-09.xml"));
        await host.LoadEcbAsync("2026-12-09");
        return host;
    }

    private static Uri Path(string path) => new(path, UriKind.Relative);

    [Fact]
    [Trait("requirement", "Q1")]
    public async Task The_list_is_newest_first_and_pages_through_every_row_once()
    {
        await using var host = await LoadedAsync();
        var client = host.Client(RatesHost.Admin);
        var keys = new System.Collections.Generic.List<string>();
        string? cursor = null;
        do
        {
            var page = await RatesHost.ReadAsync(await client.GetAsync(Path("/api/v1/exchange-rates?limit=7&includeTotal=true" + (cursor is null ? "" : "&cursor=" + Uri.EscapeDataString(cursor)))));
            Assert.Equal(89, page.GetProperty("totalCount").GetInt32());
            keys.AddRange(page.GetProperty("items").EnumerateArray().Select(static i => $"{i.GetProperty("date").GetString()} {i.GetProperty("source").GetString()} {i.GetProperty("currency").GetString()}"));
            cursor = page.GetProperty("nextCursor").GetString();
        }
        while (cursor is not null);

        Assert.Equal(89, keys.Distinct().Count());
        Assert.Equal(89, keys.Count);
        Assert.StartsWith("2026-12-09 ecb AUD", keys[0], StringComparison.Ordinal);
        Assert.Equal(keys.Select(static k => k[..10]).OrderByDescending(static d => d, StringComparer.Ordinal), keys.Select(static k => k[..10]));
    }

    [Fact]
    [Trait("requirement", "Q1")]
    public async Task The_list_filters_by_date_source_and_currency_and_sorts_by_date()
    {
        await using var host = await LoadedAsync();
        var client = host.Client(RatesHost.Admin);

        var filtered = await RatesHost.ReadAsync(await client.GetAsync(Path("/api/v1/exchange-rates?filter[source]=cnb&filter[currency]=eur,USD&sort=date")));
        Assert.Equal(["2026-11-30 EUR", "2026-11-30 USD", "2026-12-01 EUR", "2026-12-01 USD"], filtered.GetProperty("items").EnumerateArray().Select(static i => i.GetProperty("date").GetString() + " " + i.GetProperty("currency").GetString()));

        var day = await RatesHost.ReadAsync(await client.GetAsync(Path("/api/v1/exchange-rates?filter[date]=2026-11-30&filter[currency]=HUF")));
        var item = Assert.Single(day.GetProperty("items").EnumerateArray());
        Assert.Equal((100, 6.598m), (item.GetProperty("amount").GetInt32(), item.GetProperty("rate").GetDecimal()));
    }

    [Theory]
    [Trait("requirement", "Q1")]
    [InlineData("filter[date]=30.11.2026")]
    [InlineData("filter[source]=nbp")]
    [InlineData("filter[currency]=euro")]
    [InlineData("filter[amount]=1")]
    [InlineData("sort=currency")]
    [InlineData("cursor=nonsense")]
    public async Task A_query_the_list_does_not_declare_or_cannot_read_is_refused(string query)
    {
        await using var host = new RatesHost();

        var response = await host.Client(RatesHost.Admin).GetAsync(Path("/api/v1/exchange-rates?" + query));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    [Trait("requirement", "Q2")]
    public async Task The_rate_on_a_date_is_the_last_one_published_on_or_before_it()
    {
        await using var host = await LoadedAsync();
        var client = host.Client(RatesHost.Admin);

        // Without a source the first one of the tenant answers (cnb).
        var rate = await RatesHost.ReadAsync(await client.GetAsync(Path("/api/v1/exchange-rates/on/2026-12-05?currency=eur")));
        Assert.Equal(("2026-12-01", "cnb", "EUR"), (rate.GetProperty("date").GetString(), rate.GetProperty("source").GetString(), rate.GetProperty("currency").GetString()));

        var ecb = await RatesHost.ReadAsync(await client.GetAsync(Path("/api/v1/exchange-rates/on/2026-12-09?currency=CZK&source=ecb")));
        Assert.Equal(24.453m, ecb.GetProperty("rate").GetDecimal());

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(Path("/api/v1/exchange-rates/on/2026-11-29?currency=EUR"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(Path("/api/v1/exchange-rates/on/2026-12-05?currency=XXX"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(Path("/api/v1/exchange-rates/on/yesterday?currency=EUR"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(Path("/api/v1/exchange-rates/on/2026-12-05"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(Path("/api/v1/exchange-rates/on/2026-12-05?currency=EUR&source=nbp"))).StatusCode);
    }

    [Fact]
    [Trait("requirement", "Q1,Q2")]
    public async Task Reading_needs_the_permission_and_shows_the_tenants_own_rates()
    {
        await using var host = await LoadedAsync();

        Assert.Equal(HttpStatusCode.Forbidden, (await host.Client(RatesHost.Nobody).GetAsync(Path("/api/v1/exchange-rates"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await host.Client(RatesHost.Nobody).GetAsync(Path("/api/v1/exchange-rates/on/2026-12-05?currency=EUR"))).StatusCode);

        var other = host.Client(Eolent.Kernel.Testing.ConformanceFixture.UserB.Subject, RatesHost.TenantB);
        Assert.Empty((await RatesHost.ReadAsync(await other.GetAsync(Path("/api/v1/exchange-rates")))).GetProperty("items").EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(Path("/api/v1/exchange-rates/on/2026-12-05?currency=EUR"))).StatusCode);
    }

    [Fact]
    [Trait("requirement", "S1,Q2,Q3")]
    public async Task With_an_unknown_id_in_the_setting_a_reader_who_names_no_source_is_told_there_is_no_rate()
    {
        await using var host = await LoadedAsync();
        await host.SetAsync("Rates.Sources", "cnb,nbp", RatesHost.TenantA);
        var client = host.Client(RatesHost.Admin);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(Path("/api/v1/exchange-rates/on/2026-12-05?currency=EUR"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(Path("/api/v1/exchange-rates/on/2026-12-05?currency=EUR&source=cnb"))).StatusCode);

        await using var scope = host.Services.CreateAsyncScope();
        using var tenant = AmbientTenantContext.Use(RatesHost.TenantA);
        Assert.Null(await scope.ServiceProvider.GetRequiredService<IExchangeRateLookup>().FindOnOrBeforeAsync(new DateOnly(2026, 12, 5), "EUR"));
    }

    [Fact]
    [Trait("requirement", "Q3")]
    public async Task Another_module_asks_through_the_contracts()
    {
        await using var host = await LoadedAsync();
        await using var scope = host.Services.CreateAsyncScope();
        using var tenant = AmbientTenantContext.Use(RatesHost.TenantA);
        var lookup = scope.ServiceProvider.GetRequiredService<IExchangeRateLookup>();

        var rate = await lookup.FindOnOrBeforeAsync(new DateOnly(2026, 12, 6), "huf");

        Assert.Equal((new DateOnly(2026, 12, 1), "cnb", "HUF", 100), (rate!.Date, rate.Source, rate.Currency, rate.Amount));
        Assert.Null(await lookup.FindOnOrBeforeAsync(new DateOnly(2026, 1, 1), "HUF"));
        await Assert.ThrowsAsync<ArgumentException>(() => lookup.FindOnOrBeforeAsync(new DateOnly(2026, 12, 6), "HUF", "nbp"));
    }
}
