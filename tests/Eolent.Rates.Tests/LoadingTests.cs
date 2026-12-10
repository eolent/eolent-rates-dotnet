using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Eolent.Rates.Application;
using Eolent.Rates.Domain;

namespace Eolent.Rates.Tests;

/// <summary>The loads of PRD L1 to L8 and the settings S1 and S2, on recorded answers.</summary>
public sealed class LoadingTests
{
    private static readonly string[] Week = ["2026-11-30", "2026-12-01", "2026-12-02", "2026-12-03", "2026-12-04"];

    [Fact]
    [Trait("requirement", "L1,L6")]
    public async Task A_recorded_week_loads_five_lists_for_the_tenant_of_the_run_only()
    {
        await using var host = new RatesHost();
        host.Bank.AnswersCnbRecordings();

        foreach (var day in Week)
        {
            await host.LoadCnbAsync(day);
        }

        var rows = await host.RowsAsync();
        Assert.Equal(Week.Select(static d => DateOnly.Parse(d, System.Globalization.CultureInfo.InvariantCulture)), rows.Select(static r => r.Date).Distinct());
        Assert.Equal(5 * 30, rows.Count);
        Assert.All(rows, static r => Assert.Equal(("cnb", RatesHost.TenantA), (r.Source, r.TenantId)));
        Assert.Empty(await host.RowsAsync(RatesHost.TenantB));

        var first = rows.Where(static r => r.Date == new DateOnly(2026, 11, 30)).ToDictionary(static r => r.Currency);
        Assert.Equal((1, 24.410m), (first["EUR"].Amount, first["EUR"].Rate));
        Assert.Equal((100, 6.598m), (first["HUF"].Amount, first["HUF"].Rate));
        Assert.Equal((1000, 1.218m), (first["IDR"].Amount, first["IDR"].Rate));
    }

    [Fact]
    [Trait("requirement", "L3")]
    public async Task Loading_the_week_again_changes_no_row_and_audits_no_update()
    {
        await using var host = new RatesHost();
        host.Bank.AnswersCnbRecordings();
        foreach (var day in Week)
        {
            await host.LoadCnbAsync(day);
        }

        var before = await host.RowsAsync();
        var audit = await host.AuditAsync();
        Assert.Equal(before.Count, audit.Count);

        foreach (var day in Week)
        {
            await host.LoadCnbAsync(day);
        }

        Assert.Equal(before.Select(static r => (r.Id, r.Rate, r.Amount, r.UpdatedAt)), (await host.RowsAsync()).Select(static r => (r.Id, r.Rate, r.Amount, r.UpdatedAt)));
        Assert.Equal(audit.Count, (await host.AuditAsync()).Count);
        Assert.Equal(5, host.Bank.Calls.Count);
    }

    [Fact]
    [Trait("requirement", "L3,L7")]
    public async Task A_correction_of_a_published_list_is_not_picked_up()
    {
        // PRD section 8: corrections of a published rate are out of scope. The published file is kept, and every later run of the same source and day reads it.
        await using var host = new RatesHost();
        var list = Bank.Recorded("cnb/2026-11-30.txt");
        host.Bank.Answers(list);
        await host.LoadCnbAsync("2026-11-30");

        host.Bank.Answers(list.Replace("|EUR|24.410", "|EUR|24.415", StringComparison.Ordinal));
        await host.LoadCnbAsync("2026-11-30");
        await host.LoadCnbAsync("2026-11-30", RatesHost.TenantB);

        Assert.Single(host.Bank.Calls);
        Assert.All(new[] { await host.RowsAsync(), await host.RowsAsync(RatesHost.TenantB) }, static rows => Assert.Equal(24.410m, rows.Single(static r => r.Currency == "EUR").Rate));
        Assert.Equal(60, (await host.AuditAsync()).Count);
    }

    [Fact]
    [Trait("requirement", "L3")]
    public async Task A_row_of_the_same_key_is_replaced_by_the_list_not_added_again()
    {
        await using var host = new RatesHost();
        host.Bank.AnswersCnbRecordings();
        await host.SeedAsync(new ExchangeRate { Id = Guid.CreateVersion7(), Date = new DateOnly(2026, 11, 30), Source = "cnb", Currency = "EUR", Amount = 1, Rate = 1m });

        await host.LoadCnbAsync("2026-11-30");

        var rows = await host.RowsAsync();
        Assert.Equal(30, rows.Count);
        Assert.Equal(24.410m, rows.Single(static r => r.Currency == "EUR").Rate);
    }

    [Theory]
    [Trait("requirement", "L4")]
    [InlineData("2026-11-17")]
    [InlineData("2026-12-06")]
    public async Task A_run_on_a_day_without_a_publication_succeeds_with_no_rows(string day)
    {
        await using var host = new RatesHost();
        host.Bank.AnswersCnbRecordings();

        await host.LoadCnbAsync(day);

        Assert.Empty(await host.RowsAsync());
    }

    [Fact]
    [Trait("requirement", "L4,L5")]
    public async Task The_list_of_23_December_is_nothing_on_the_holiday_and_not_published_yet_on_a_working_day()
    {
        await using var host = new RatesHost();
        host.Bank.Answers(Bank.Composed("cnb-2026-12-23.txt"));

        await host.LoadCnbAsync("2026-12-24");
        await Assert.ThrowsAsync<RatesNotPublishedException>(() => host.LoadCnbAsync("2026-12-22"));

        Assert.Empty(await host.RowsAsync());
    }

    [Fact]
    [Trait("requirement", "L5")]
    public async Task A_list_published_late_is_loaded_by_a_later_attempt()
    {
        await using var host = new RatesHost();
        host.Bank.Answers(Bank.Recorded("cnb/2026-11-30.txt"));

        var failure = await Assert.ThrowsAsync<RatesNotPublishedException>(() => host.LoadCnbAsync("2026-12-01"));
        Assert.Contains("2026-11-30", failure.Message, StringComparison.Ordinal);
        Assert.Empty(await host.RowsAsync());

        host.Bank.Answers(Bank.Recorded("cnb/2026-12-01.txt"));
        await host.LoadCnbAsync("2026-12-01");

        Assert.Equal(30, (await host.RowsAsync()).Count);
        Assert.Equal(2, host.Bank.Calls.Count);
    }

    [Fact]
    [Trait("requirement", "L5")]
    public async Task The_date_of_a_run_is_the_date_in_the_zone_of_the_source()
    {
        await using var host = new RatesHost();
        host.Bank.AnswersCnbRecordings();

        // 23:30 UTC on 30 November is 1 December in Prague.
        await host.LoadAsync(Api.CnbLoadJob.Name, RatesHost.TenantA, "2026-11-30T23:30:00+00:00");

        Assert.Equal(new DateOnly(2026, 12, 1), Assert.Single((await host.RowsAsync()).Select(static r => r.Date).Distinct()));
    }

    [Fact]
    [Trait("requirement", "L7")]
    public async Task Two_tenants_of_a_published_day_cause_one_call()
    {
        await using var host = new RatesHost();
        host.Bank.AnswersCnbRecordings();

        await Task.WhenAll(host.LoadCnbAsync("2026-11-30", RatesHost.TenantA), host.LoadCnbAsync("2026-11-30", RatesHost.TenantB));

        Assert.Single(host.Bank.Calls);
        Assert.Equal(30, (await host.RowsAsync(RatesHost.TenantA)).Count);
        Assert.Equal(30, (await host.RowsAsync(RatesHost.TenantB)).Count);
    }

    [Fact]
    [Trait("requirement", "L7")]
    public async Task The_answer_of_a_day_without_a_publication_is_fetched_once()
    {
        await using var host = new RatesHost();
        host.Bank.AnswersCnbRecordings();

        await host.LoadCnbAsync("2026-12-06", RatesHost.TenantA);
        await host.LoadCnbAsync("2026-12-06", RatesHost.TenantB);

        Assert.Single(host.Bank.Calls);
    }

    [Theory]
    [Trait("requirement", "L8")]
    [InlineData("<html>down</html>")]
    [InlineData("")]
    [InlineData("30 Nov 2026 #229\nCountry|Currency|Amount|Code|Rate\n")]
    [InlineData("30 Nov 2026 #229\nCountry|Currency|Amount|Code|Rate\nEMU|euro|1|EUR|24,410\n")]
    [InlineData("30 Nov 2026 #229\nCountry|Currency|Amount|Code|Rate\nEMU|euro|0|EUR|24.410\n")]
    [InlineData("30 Nov 2026 #229\nCountry|Currency|Amount|Code|Rate\nEMU|euro|1|EUR|24.4100001\n")]
    [InlineData("30 Nov 2026 #229\nCountry|Currency|Amount|Code|Rate\nEMU|euro|1|EUR|24.410\nEMU|euro|1|EUR|24.410\n")]
    public async Task A_malformed_answer_fails_the_attempt_changes_nothing_and_is_not_kept(string body)
    {
        await using var host = new RatesHost();
        host.Bank.Answers(body);

        await Assert.ThrowsAsync<RatesFormatException>(() => host.LoadCnbAsync("2026-11-30"));

        Assert.Empty(await host.RowsAsync());
        host.Bank.AnswersCnbRecordings();
        await host.LoadCnbAsync("2026-11-30");
        Assert.Equal(30, (await host.RowsAsync()).Count);
    }

    [Fact]
    [Trait("requirement", "L8")]
    public async Task A_server_error_fails_the_attempt()
    {
        await using var host = new RatesHost();
        host.Bank.Answers(_ => Bank.Text("busy", HttpStatusCode.ServiceUnavailable));

        await Assert.ThrowsAsync<HttpRequestException>(() => host.LoadCnbAsync("2026-11-30"));

        Assert.Empty(await host.RowsAsync());
    }

    [Fact]
    [Trait("requirement", "L8")]
    public async Task A_timeout_fails_the_attempt()
    {
        await using var host = new RatesHost();
        host.Bank.Answers(_ => throw new TimeoutException("No answer in time."));

        await Assert.ThrowsAsync<TimeoutException>(() => host.LoadCnbAsync("2026-11-30"));

        Assert.Empty(await host.RowsAsync());
    }

    [Fact]
    [Trait("requirement", "L1,L2")]
    public async Task The_recorded_ECB_list_loads_with_units_per_euro()
    {
        await using var host = new RatesHost();
        await host.SetAsync("Rates.Sources", "cnb,ecb", RatesHost.TenantA);
        host.Bank.Answers(Bank.Recorded("ecb/2026-12-09.xml"));

        await host.LoadEcbAsync("2026-12-09");

        var rows = await host.RowsAsync();
        Assert.Equal(29, rows.Count);
        Assert.All(rows, static r => Assert.Equal(("ecb", 1), (r.Source, r.Amount)));
        Assert.Equal(24.453m, rows.Single(static r => r.Currency == "CZK").Rate);
    }

    [Fact]
    [Trait("requirement", "L4,L5")]
    public async Task The_ECB_list_follows_the_TARGET_days()
    {
        await using var host = new RatesHost();
        await host.SetAsync("Rates.Sources", "ecb", RatesHost.TenantA);
        host.Bank.Answers(Bank.Recorded("ecb/2026-12-09.xml"));

        // 25 December is a closing day of TARGET: nothing; 10 December is not: the list is late.
        await host.LoadEcbAsync("2026-12-25");
        await Assert.ThrowsAsync<RatesNotPublishedException>(() => host.LoadEcbAsync("2026-12-10"));

        Assert.Empty(await host.RowsAsync());
    }

    [Fact]
    [Trait("requirement", "S1")]
    public async Task A_source_the_tenant_does_not_use_loads_nothing_and_is_not_called()
    {
        await using var host = new RatesHost();

        await host.LoadEcbAsync("2026-12-09");

        Assert.Empty(host.Bank.Calls);
        Assert.Empty(await host.RowsAsync());
    }

    [Fact]
    [Trait("requirement", "S1")]
    public async Task An_unknown_source_id_is_refused()
    {
        await using var host = new RatesHost();
        await host.SetAsync("Rates.Sources", "cnb,nbp", RatesHost.TenantA);

        var refusal = await Assert.ThrowsAsync<InvalidOperationException>(() => host.LoadCnbAsync("2026-11-30"));

        Assert.Contains("nbp", refusal.Message, StringComparison.Ordinal);
        Assert.Empty(host.Bank.Calls);
    }

    [Fact]
    [Trait("requirement", "S2")]
    public async Task The_base_address_of_a_source_is_a_setting()
    {
        await using var host = new RatesHost();
        host.Bank.AnswersCnbRecordings();
        await host.LoadCnbAsync("2026-11-30");
        await host.SetAsync("Rates.Cnb.BaseAddress", "https://rates.example.test/stub");
        await host.LoadCnbAsync("2026-12-01");

        var calls = host.Bank.Requests;
        Assert.Equal("https://www.cnb.cz/en/financial-markets/foreign-exchange-market/central-bank-exchange-rate-fixing/central-bank-exchange-rate-fixing/daily.txt?date=30.11.2026", calls[0].AbsoluteUri);
        Assert.Equal("https://rates.example.test/stub/en/financial-markets/foreign-exchange-market/central-bank-exchange-rate-fixing/central-bank-exchange-rate-fixing/daily.txt?date=01.12.2026", calls[1].AbsoluteUri);
    }
}
