using System;
using Eolent.Kernel.Modules;
using Microsoft.Extensions.DependencyInjection;

namespace Eolent.Rates.Api;

/// <summary>The Rates module: published exchange rates. Add it with <c>builder.AddModule(new RatesModule())</c>.</summary>
public sealed class RatesModule : EolentModule
{
    /// <inheritdoc />
    public override void ConfigureServices(IServiceCollection services) => ArgumentNullException.ThrowIfNull(services);
}
