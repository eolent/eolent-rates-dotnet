using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Eolent.Kernel.Settings;
using Eolent.Rates.Contracts;

namespace Eolent.Rates.Application;

/// <summary>The setting <c>Rates.Sources</c> (PRD S1).</summary>
public static class SourceSetting
{
    /// <summary>The name of the setting.</summary>
    public const string Name = "Rates.Sources";

    /// <summary>The source ids of a comma-separated list, without repeats, in the order written.</summary>
    /// <exception cref="InvalidOperationException">An id is not a source of the module.</exception>
    public static IReadOnlyList<string> Parse(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var ids = value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct(StringComparer.Ordinal).ToList();
        var unknown = ids.Find(static id => !RateSources.All.Contains(id));
        return unknown is null
            ? ids
            : throw new InvalidOperationException($"The setting {Name} names the unknown source \"{unknown}\"; the sources are {string.Join(", ", RateSources.All)}.");
    }

    /// <summary>The sources of the current tenant.</summary>
    public static async Task<IReadOnlyList<string>> ReadAsync(ISettings settings, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return Parse(await settings.GetAsync<string>(Name, null, cancellationToken).ConfigureAwait(false));
    }
}
