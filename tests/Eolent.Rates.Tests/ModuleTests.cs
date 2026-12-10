using Eolent.Kernel.Modules;
using Eolent.Rates.Api;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace Eolent.Rates.Tests;

/// <summary>The manifest is valid: the application starts with the module.</summary>
public sealed class ModuleTests
{
    [Fact]
    public void The_module_loads()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddEolent(modules => modules.AddModule(new RatesModule()));
        using var app = builder.Build();

        Assert.Contains(app.Services.GetRequiredService<IModuleCatalog>().Manifests, static m => m.Name == "rates");
    }
}
