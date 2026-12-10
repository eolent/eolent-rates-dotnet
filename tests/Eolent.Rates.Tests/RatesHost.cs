using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Eolent.Audit.Api;
using Eolent.Kernel.AspNetCore;
using Eolent.Kernel.Authorization;
using Eolent.Kernel.Data;
using Eolent.Kernel.Events;
using Eolent.Kernel.Jobs;
using Eolent.Kernel.Modules;
using Eolent.Kernel.Settings;
using Eolent.Kernel.Tenants;
using Eolent.Kernel.Testing;
using Eolent.Rates.Api;
using Eolent.Rates.Domain;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Eolent.Rates.Tests;

/// <summary>
/// The Rates module in a real pipeline (tenancy, authentication, permissions, errors, settings, audit, the data layer), with the sources answered by <see cref="Bank"/>. The database is the in-memory provider
/// unless one is given.
/// </summary>
public sealed class RatesHost : IAsyncDisposable
{
    public static readonly Guid Admin = Guid.Parse("a0000000-0000-4000-8000-0000000000aa");

    public static readonly Guid Nobody = Guid.Parse("a0000000-0000-4000-8000-0000000000bb");

    public static readonly Guid TenantA = ConformanceFixture.TenantA;

    public static readonly Guid TenantB = ConformanceFixture.TenantB;

    private readonly WebApplication _app;
    private readonly TestTokenIssuer _issuer = new();

    private sealed class Context(DbContextOptions<Context> options, ITenantContext tenant, IModuleCatalog catalog, IEnumerable<IModuleModel> models)
        : EolentDbContext(options, tenant, catalog, models);

    private sealed class Tenants : ITenantDirectory
    {
        private static readonly TenantInfo[] All = [new(TenantA, "alpha", TenantStatus.Active), new(TenantB, "beta", TenantStatus.Active)];

        public Task<TenantInfo?> FindByIdAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(All.FirstOrDefault(t => t.Id == id));

        public Task<TenantInfo?> FindBySlugAsync(string slug, CancellationToken cancellationToken) => Task.FromResult(All.FirstOrDefault(t => t.Slug == slug));
    }

    /// <param name="audit">With the audit module and audit recording; without them the description of the host is the module's alone.</param>
    public RatesHost(bool audit = true)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddEolent(modules =>
        {
            if (audit)
            {
                modules.AddModule(new AuditModule());
            }

            modules.AddModule(new RatesModule());
        });
        builder.Services.AddHttpClient("Rates.Cnb").ConfigurePrimaryHttpMessageHandler(() => Bank);
        builder.Services.AddHttpClient("Rates.Ecb").ConfigurePrimaryHttpMessageHandler(() => Bank);
        builder.Services.AddEolentTenancy();
        builder.Services.AddSingleton<ITenantDirectory, Tenants>();
        builder.Services.AddEolentAuthorization();
        var grants = new InMemoryGrantStore();
        grants.Set(Admin, TenantA, true);
        grants.Set(Nobody, TenantA, false);
        grants.Set(ConformanceFixture.UserB.Subject, TenantB, true);
        builder.Services.AddSingleton<IGrantStore>(grants);
        builder.Services.AddSingleton<IFeatureOverrideStore, InMemoryFeatureOverrideStore>();
        builder.Services.AddSingleton<ISettingStore, InMemorySettingStore>();
        builder.Services.AddEolentSettings();
        builder.Services.AddEolentListQueries();
        var database = Guid.NewGuid().ToString();
        builder.Services.AddEolentData<Context>((_, options) => options.UseInMemoryDatabase(database));
        if (audit)
        {
            builder.Services.AddEolentAudit();
        }

        builder.Services.AddEolentOutbox();
        builder.Services.AddEolentTestAuthentication(_issuer);
        _app = builder.Build();
        _app.UseEolentProblemDetails();
        _app.UseRouting();
        _app.UseAuthentication();
        _app.UseEolentAuthenticationCheck();
        _app.UseEolentTenancy();
        _app.UseEolentAuthorization();
        _app.MapEolentRates();
        _app.MapEolentOpenApi(options => options.Title = "Eolent Rates");
        _app.StartAsync().GetAwaiter().GetResult();
    }

    public Bank Bank { get; } = new();

    public IServiceProvider Services => _app.Services;

    /// <summary>One attempt of a load job in a tenant, as the scheduler runs it: tenant context, system actor, a scope of its own.</summary>
    public async Task LoadAsync(string job, Guid tenant, string at)
    {
        var scheduledAt = DateTimeOffset.Parse(at, System.Globalization.CultureInfo.InvariantCulture);
        await using var scope = _app.Services.CreateAsyncScope();
        using (AmbientTenantContext.Use(tenant))
        using (AmbientEventContext.Use(new EventContext(tenant, ActorType.System, null)))
        {
            var instance = (IJob)scope.ServiceProvider.GetRequiredService(job == CnbLoadJob.Name ? typeof(CnbLoadJob) : typeof(EcbLoadJob));
            await instance.RunAsync(new JobContext(job, Guid.CreateVersion7(), tenant, scheduledAt, JobTrigger.Manual, 1, 8), CancellationToken.None);
        }
    }

    /// <summary>The ČNB load of a day, at 15:00 in Prague (winter time).</summary>
    public Task LoadCnbAsync(string date, Guid? tenant = null) => LoadAsync(CnbLoadJob.Name, tenant ?? TenantA, date + "T15:00:00+01:00");

    public Task LoadEcbAsync(string date, Guid? tenant = null) => LoadAsync(EcbLoadJob.Name, tenant ?? TenantA, date + "T16:30:00+01:00");

    public async Task SetAsync(string setting, string value, Guid? tenant = null)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var settings = scope.ServiceProvider.GetRequiredService<ISettings>();
        await settings.SetAsync(setting, tenant is null ? SettingLevel.Global : SettingLevel.Tenant, value, tenant is null ? SettingContext.Global : new SettingContext(tenant));
    }

    public async Task<List<ExchangeRate>> RowsAsync(Guid? tenant = null)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        using (AmbientTenantContext.Use(tenant ?? TenantA))
        {
            return await scope.ServiceProvider.GetRequiredService<EolentDbContext>().Set<ExchangeRate>().AsNoTracking().OrderBy(static r => r.Date).ThenBy(static r => r.Source).ThenBy(static r => r.Currency).ToListAsync();
        }
    }

    /// <summary>Puts a row into a tenant's table, as an earlier load would have.</summary>
    public async Task SeedAsync(ExchangeRate rate, Guid? tenant = null)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        using (AmbientTenantContext.Use(tenant ?? TenantA))
        {
            var context = scope.ServiceProvider.GetRequiredService<EolentDbContext>();
            context.Set<ExchangeRate>().Add(rate);
            await context.SaveChangesAsync();
        }
    }

    /// <summary>The audit entries written so far, as the events of the outbox.</summary>
    public async Task<List<string>> AuditAsync()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<EolentDbContext>().Outbox.AsNoTracking().Where(static r => r.Type == "audit.entry.recorded").Select(static r => r.Json).ToListAsync();
    }

    public HttpClient Client(Guid subject, Guid? tenant = null)
    {
        var client = _app.GetTestClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _issuer.Issue(new TestPrincipal("test", subject, tenant ?? TenantA)));
        return client;
    }

    public static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
        _issuer.Dispose();
    }
}
