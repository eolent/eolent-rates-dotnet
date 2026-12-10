using System;
using Eolent.Kernel.Tenants;

namespace Eolent.Rates.Domain;

/// <summary>One currency of one published list, as the tenant keeps it (ERD section 3). It is created by a load and replaced only by a later publication for the same key.</summary>
public sealed class ExchangeRate : ITenantScoped
{
    /// <summary>The id.</summary>
    public Guid Id { get; set; }

    /// <summary>The tenant that holds the copy.</summary>
    public Guid TenantId { get; set; }

    /// <summary>The publication date the list carries.</summary>
    public DateOnly Date { get; set; }

    /// <summary>The source: <c>cnb</c> or <c>ecb</c>.</summary>
    public string Source { get; set; } = string.Empty;

    /// <summary>ISO 4217, upper case.</summary>
    public string Currency { get; set; } = string.Empty;

    /// <summary>The units the rate is for, as published (PRD L6).</summary>
    public int Amount { get; set; }

    /// <summary>The rate, as published. ČNB: CZK per <see cref="Amount"/> units; ECB: units of the currency per 1 EUR.</summary>
    public decimal Rate { get; set; }

    /// <summary>When the row was created.</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>When a later publication last changed it.</summary>
    public DateTimeOffset UpdatedAt { get; set; }
}
