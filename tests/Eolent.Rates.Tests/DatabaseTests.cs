using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Eolent.Jobs.Api;
using Eolent.Kernel.Data;
using Eolent.Kernel.Data.PostgreSql;
using Eolent.Kernel.Data.SqlServer;
using Eolent.Kernel.Jobs;
using Eolent.Kernel.Modules;
using Eolent.Kernel.Settings;
using Eolent.Kernel.Tenants;
using Eolent.Kernel.Testing.Data.PostgreSql;
using Eolent.Kernel.Testing.Data.SqlServer;
using Eolent.Rates.Api;
using Eolent.Rates.Application;
using Eolent.Rates.Domain;
using Eolent.Rates.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Eolent.Rates.Tests;

// The data contract of the module on each tier 1 database, through the kernel's test packages: one server in Docker per run, a database per test whose schema is built from the models.
// Every class here carries the trait Category=Database, so the build job leaves them out, and the trait Database=<name>, which the data jobs select by.

/// <summary>One database server and the schema of the modules on it.</summary>
public abstract class RatesDataContract
{
    private static readonly Guid TenantA = Guid.Parse("a1111111-0000-4000-8000-000000000001");
    private static readonly Guid TenantB = Guid.Parse("a2222222-0000-4000-8000-000000000002");

    protected abstract void UseProvider(DbContextOptionsBuilder builder, string database);

    private sealed class Context(DbContextOptions<Context> options, ITenantContext tenant, IEnumerable<IModuleModel> models)
        : EolentDbContext(options, tenant, null, models);

    private sealed class ActiveTenants : IActiveTenantList
    {
        public Task<IReadOnlyList<Guid>> ListActiveAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<Guid>>([TenantA, TenantB]);
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; }

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private ServiceProvider Instance(string database, Clock clock, Bank bank)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(clock);
        services.AddEolent(modules => modules.AddModule(new JobsModule()).AddModule(new RatesModule()));
        services.AddHttpClient("Rates.Cnb").ConfigurePrimaryHttpMessageHandler(() => bank);
        services.AddHttpClient("Rates.Ecb").ConfigurePrimaryHttpMessageHandler(() => bank);
        services.AddEolentTenancy();
        services.AddSingleton<ISettingStore, InMemorySettingStore>();
        services.AddEolentSettings();
        services.AddSingleton<IActiveTenantList, ActiveTenants>();
        services.AddEolentData<Context>((_, options) => UseProvider(options, database));
        services.AddEolentOutbox();
        // The scheduler starts at most MaxConcurrentRuns runs a tick and picks the due ones by time and then by id, which is random. When the test clock jumps a day, five runs are due at once
        // (the ČNB and ECB loads of two tenants and the daily clean-up), so with the default of four a random one waits for the next tick and the schedule the tests assert shifts.
        services.AddEolentJobs(static options => options.MaxConcurrentRuns = 16);
        var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        scope.ServiceProvider.GetRequiredService<EolentDbContext>().Database.EnsureCreated();
        return provider;
    }

    private static async Task<T> InTenantAsync<T>(IServiceProvider provider, Guid tenant, Func<EolentDbContext, Task<T>> work)
    {
        await using var scope = provider.CreateAsyncScope();
        using (AmbientTenantContext.Use(tenant))
        {
            return await work(scope.ServiceProvider.GetRequiredService<EolentDbContext>());
        }
    }

    private static ExchangeRate Row(string currency, DateOnly date, decimal rate = 1m, string source = "cnb")
        => new() { Id = Guid.CreateVersion7(), Date = date, Source = source, Currency = currency, Amount = 1, Rate = rate, CreatedAt = DateTimeOffset.UnixEpoch, UpdatedAt = DateTimeOffset.UnixEpoch };

    [Fact]
    [Trait("requirement", "L3")]
    public async Task The_database_keeps_one_row_per_tenant_date_source_and_currency()
    {
        await using var provider = Instance(Guid.NewGuid().ToString("N"), new Clock(), new Bank());
        var day = new DateOnly(2026, 11, 30);
        Task<int> Add(Guid tenant, params ExchangeRate[] rows) => InTenantAsync(provider, tenant, context =>
        {
            context.AddRange(rows);
            return context.SaveChangesAsync();
        });

        await Add(TenantA, Row("EUR", day, 24.410m), Row("EUR", day, 1m, "ecb"));
        await Add(TenantB, Row("EUR", day, 24.410m));
        await Assert.ThrowsAnyAsync<Exception>(() => Add(TenantA, Row("EUR", day, 9m)));
        await Assert.ThrowsAnyAsync<Exception>(() => Add(TenantA, Row("USD", day, 0m)));
        await Assert.ThrowsAnyAsync<Exception>(() => Add(TenantA, Row("USD", day, 1m, "nbp")));

        var kept = await InTenantAsync(provider, TenantA, context => context.Set<ExchangeRate>().AsNoTracking().OrderBy(static r => r.Source).ToListAsync());
        Assert.Equal([24.410m, 1m], kept.Select(static r => r.Rate));
    }

    [Fact]
    [Trait("requirement", "L7")]
    public async Task Two_instances_that_fetch_the_same_list_at_once_do_not_fail_and_keep_one_body()
    {
        var database = Guid.NewGuid().ToString("N");
        await using var one = Instance(database, new Clock(), new Bank());
        await using var two = Instance(database, new Clock(), new Bank());
        var both = new TaskCompletionSource();
        var waiting = 0;

        Task<string> Fetch(IServiceProvider provider, string body) => provider.GetRequiredService<IFetchedFiles>().GetOrFetchAsync(
            "cnb",
            new DateOnly(2026, 11, 30),
            async _ =>
            {
                if (Interlocked.Increment(ref waiting) == 2)
                {
                    both.SetResult();
                }

                await both.Task.WaitAsync(TimeSpan.FromSeconds(30), CancellationToken.None);
                return body;
            },
            static _ => true,
            CancellationToken.None);

        var answers = await Task.WhenAll(Task.Run(() => Fetch(one, "first")), Task.Run(() => Fetch(two, "second")));

        Assert.Equal(answers[0], answers[1]);
        Assert.Equal(answers[0], Assert.Single(await InTenantAsync(one, TenantA, context => context.Set<FetchedFile>().Select(static f => f.Body).ToListAsync())));
    }

    [Fact]
    [Trait("requirement", "Q1,Q2")]
    public async Task The_list_pages_in_order_and_the_rate_on_a_date_is_the_last_one_before_it()
    {
        await using var provider = Instance(Guid.NewGuid().ToString("N"), new Clock(), new Bank());
        var (first, second) = (new DateOnly(2026, 11, 30), new DateOnly(2026, 12, 1));
        await InTenantAsync(provider, TenantA, context =>
        {
            context.AddRange(Row("USD", first, 3m), Row("EUR", first), Row("EUR", second, 2m), Row("CHF", second), Row("EUR", second, 5m, "ecb"));
            return context.SaveChangesAsync();
        });

        foreach (var descending in new[] { true, false })
        {
            var keys = new List<string>();
            RatePosition? after = null;
            RatePage page;
            do
            {
                page = await InTenantAsync(provider, TenantA, context => new EfExchangeRateStore(context).ListAsync(new RateFilter([], [], []), descending, after, 2, CancellationToken.None));
                keys.AddRange(page.Items.Select(static r => $"{r.Date.Day} {r.Source} {r.Currency}"));
                after = new RatePosition(page.Items[^1].Date, page.Items[^1].Source, page.Items[^1].Currency);
            }
            while (page.HasMore);

            string[] newest = ["1 cnb CHF", "1 cnb EUR", "1 ecb EUR"];
            string[] oldest = ["30 cnb EUR", "30 cnb USD"];
            Assert.Equal(descending ? [.. newest, .. oldest] : [.. oldest, .. newest], keys);
        }

        var found = await InTenantAsync(provider, TenantA, context => new EfExchangeRateStore(context).OnOrBeforeAsync("cnb", "EUR", new DateOnly(2026, 12, 31), CancellationToken.None));
        Assert.Equal((second, 2m), (found!.Date, found.Rate));
        var filtered = await InTenantAsync(provider, TenantA, context => new EfExchangeRateStore(context).CountAsync(new RateFilter([first], ["cnb"], ["EUR", "USD"]), CancellationToken.None));
        Assert.Equal(2, filtered);
    }

    [Fact]
    [Trait("requirement", "L1,L2,L5")]
    public async Task The_scheduler_loads_each_tenant_at_15_00_in_Prague_and_retries_a_late_list_after_15_minutes()
    {
        // Monday 30 November 2026, 14:59 in Prague.
        var clock = new Clock { Now = new DateTimeOffset(2026, 11, 30, 13, 59, 0, TimeSpan.Zero) };
        var bank = new Bank();
        bank.Answers(Bank.Recorded("cnb/2026-11-30.txt"));
        await using var provider = Instance(Guid.NewGuid().ToString("N"), clock, bank);
        var scheduler = provider.GetRequiredService<JobScheduler>();

        async Task TickAsync(TimeSpan forward)
        {
            clock.Now += forward;
            await scheduler.TickAsync(CancellationToken.None);
            await scheduler.WhenIdleAsync();
        }

        Task<List<ExchangeRate>> Rows(Guid tenant) => InTenantAsync(provider, tenant, context => context.Set<ExchangeRate>().AsNoTracking().ToListAsync());

        await TickAsync(TimeSpan.Zero);
        Assert.Empty(bank.Calls);

        await TickAsync(TimeSpan.FromMinutes(1));
        Assert.Equal(30, (await Rows(TenantA)).Count);
        Assert.Equal(30, (await Rows(TenantB)).Count);
        Assert.Single(bank.Calls);

        // Tuesday 15:00: the list is not there yet, and 15 minutes later it is.
        await TickAsync(TimeSpan.FromDays(1));
        Assert.Equal(30, (await Rows(TenantA)).Count);
        bank.Answers(Bank.Recorded("cnb/2026-12-01.txt"));
        await TickAsync(TimeSpan.FromMinutes(14));
        Assert.Equal(30, (await Rows(TenantA)).Count);
        await TickAsync(TimeSpan.FromMinutes(1));
        Assert.Equal(60, (await Rows(TenantA)).Count);
        Assert.Equal(60, (await Rows(TenantB)).Count);
    }
}

/// <summary>One PostgreSQL server for the tests of the class.</summary>
public sealed class PostgreSqlFixture : IAsyncLifetime
{
    public PostgreSqlTestServer Server { get; } = new();

    public Task InitializeAsync() => Server.StartAsync();

    public async Task DisposeAsync() => await Server.DisposeAsync();
}

/// <summary>One SQL Server for the tests of the class. It runs the Developer edition of the Microsoft image with <c>ACCEPT_EULA=Y</c>: running these tests accepts Microsoft's licence terms for that image.</summary>
public sealed class SqlServerFixture : IAsyncLifetime
{
    public SqlServerTestServer Server { get; } = new();

    public Task InitializeAsync() => Server.StartAsync();

    public async Task DisposeAsync() => await Server.DisposeAsync();
}

[Trait("Category", "Database")]
[Trait("Database", "postgresql")]
public sealed class PostgreSqlRatesDataTests(PostgreSqlFixture fixture) : RatesDataContract, IClassFixture<PostgreSqlFixture>
{
    protected override void UseProvider(DbContextOptionsBuilder builder, string database) => builder.UseEolentPostgreSql(fixture.Server.Database(database, static _ => { }));
}

[Trait("Category", "Database")]
[Trait("Database", "sqlserver")]
public sealed class SqlServerRatesDataTests(SqlServerFixture fixture) : RatesDataContract, IClassFixture<SqlServerFixture>
{
    protected override void UseProvider(DbContextOptionsBuilder builder, string database) => builder.UseEolentSqlServer(fixture.Server.Database(database, static _ => { }));
}
