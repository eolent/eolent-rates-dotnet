using System;
using System.Threading;
using System.Threading.Tasks;
using Eolent.Kernel.Jobs;
using Eolent.Rates.Application;

namespace Eolent.Rates.Api;

/// <summary>The load job of one source (PRD L1, L2). It runs in the tenant the scheduler set.</summary>
public abstract class LoadRatesJob : IJob
{
    private readonly RatesLoader _loader;
    private readonly IRatesProvider _provider;

    private protected LoadRatesJob(RatesLoader loader, IRatesProvider provider)
    {
        _loader = loader;
        _provider = provider;
    }

    /// <inheritdoc />
    public Task RunAsync(JobContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        // The date asked for is the occurrence's date where the source publishes; a retry keeps it, because it keeps the occurrence.
        var requested = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(context.ScheduledAt, _provider.TimeZone).DateTime);
        return _loader.LoadAsync(_provider, requested, cancellationToken);
    }
}

/// <summary><c>Rates.Cnb.Load</c>.</summary>
public sealed class CnbLoadJob(RatesLoader loader, Infrastructure.CnbRatesProvider provider) : LoadRatesJob(loader, provider)
{
    /// <summary>The job's name.</summary>
    public const string Name = "Rates.Cnb.Load";
}

/// <summary><c>Rates.Ecb.Load</c>.</summary>
public sealed class EcbLoadJob(RatesLoader loader, Infrastructure.EcbRatesProvider provider) : LoadRatesJob(loader, provider)
{
    /// <summary>The job's name.</summary>
    public const string Name = "Rates.Ecb.Load";
}
