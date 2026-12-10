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
        var ids = Split(value);
        var unknown = ids.Find(static id => !RateSources.All.Contains(id));
        return unknown is null
            ? ids
            : throw new InvalidOperationException($"The setting {Name} names the unknown source \"{unknown}\"; the sources are {string.Join(", ", RateSources.All)}.");
    }

    /// <summary>
    /// The source that answers a reader who names none: the first one the current tenant uses, or null when it uses none or the setting names an id that is not a source. A load fails on such a setting
    /// (<see cref="ReadAsync"/>); a reader is told there is no rate.
    /// </summary>
    public static async Task<string?> ReadDefaultAsync(ISettings settings, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var ids = Split(await settings.GetAsync<string>(Name, null, cancellationToken).ConfigureAwait(false));
        return ids.TrueForAll(static id => RateSources.All.Contains(id)) ? ids.FirstOrDefault() : null;
    }

    private static List<string> Split(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct(StringComparer.Ordinal).ToList();
    }

    /// <summary>The sources of the current tenant.</summary>
    public static async Task<IReadOnlyList<string>> ReadAsync(ISettings settings, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return Parse(await settings.GetAsync<string>(Name, null, cancellationToken).ConfigureAwait(false));
    }
}
