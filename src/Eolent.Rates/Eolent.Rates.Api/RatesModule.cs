using System;
using Eolent.Kernel.Data;
using Eolent.Kernel.Http;
using Eolent.Kernel.Jobs;
using Eolent.Kernel.Modules;
using Eolent.Rates.Application;
using Eolent.Rates.Contracts;
using Eolent.Rates.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Eolent.Rates.Api;

/// <summary>
/// The Rates module: published exchange rates. Add it with <c>builder.AddModule(new RatesModule())</c>; give the application's context the module's model (<c>IModuleModel</c>, which this registers), add the
/// jobs module and <c>AddEolentJobs</c>, <c>AddEolentSettings</c> and <c>AddEolentListQueries</c>, and map the operations with <c>endpoints.MapEolentRates()</c>.
/// </summary>
public sealed class RatesModule : EolentModule
{
    private const int MaxFileBytes = 1024 * 1024;

    /// <inheritdoc />
    public override void ConfigureServices(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IModuleModel, RatesModel>());
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<IFetchedFiles, EfFetchedFiles>();
        services.TryAddScoped<IExchangeRateStore, EfExchangeRateStore>();
        services.TryAddScoped<RatesLoader>();
        services.TryAddScoped<ExchangeRateService>();

        // Other modules use this one only through its Contracts project (ADR 0009).
        services.TryAddScoped<IExchangeRateLookup>(static provider => provider.GetRequiredService<ExchangeRateService>());

        services.AddEolentHttpClient<CnbRatesProvider, CnbRatesProvider>("Rates.Cnb", static o => o.BaseAddressSetting = CnbRatesProvider.BaseAddressSetting)
            .ConfigureHttpClient(static client => client.MaxResponseContentBufferSize = MaxFileBytes);
        services.AddEolentHttpClient<EcbRatesProvider, EcbRatesProvider>("Rates.Ecb", static o => o.BaseAddressSetting = EcbRatesProvider.BaseAddressSetting)
            .ConfigureHttpClient(static client => client.MaxResponseContentBufferSize = MaxFileBytes);

        services.AddEolentCalendar(TargetDaysCalendar.Name, new TargetDaysCalendar());
        services.AddEolentJob<CnbLoadJob>(CnbLoadJob.Name);
        services.AddEolentJob<EcbLoadJob>(EcbLoadJob.Name);
    }
}
