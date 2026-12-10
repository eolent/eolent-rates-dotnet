using System;
using Eolent.Kernel.Data;
using Eolent.Rates.Domain;
using Microsoft.EntityFrameworkCore;

namespace Eolent.Rates.Infrastructure;

/// <summary>A fetched public file (ERD section 3). Infrastructure of the module, like the outbox: it is not an entity of the manifest and holds no tenant data.</summary>
public sealed class FetchedFile
{
    /// <summary>The source.</summary>
    public string Source { get; set; } = string.Empty;

    /// <summary>The date the run asked for.</summary>
    public DateOnly RequestedDate { get; set; }

    /// <summary>The file as received.</summary>
    public string Body { get; set; } = string.Empty;

    /// <summary>When it was fetched.</summary>
    public DateTimeOffset FetchedAt { get; set; }
}

/// <summary>The tables of the module. The application's migrations create them from the combined model (modules ship no migrations).</summary>
public sealed class RatesModel : IModuleModel
{
    /// <inheritdoc />
    public void Configure(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.Entity<ExchangeRate>(rate =>
        {
            rate.ToTable("rates_exchange_rate");
            rate.HasKey(static r => r.Id);
            rate.Property(static r => r.Id).ValueGeneratedNever();
            rate.Property(static r => r.Source).HasMaxLength(20).IsRequired();
            rate.Property(static r => r.Currency).HasMaxLength(3).IsRequired();
            rate.Property(static r => r.Rate).HasPrecision(18, 6);
            rate.ToTable(static t =>
            {
                t.HasCheckConstraint("ck_rates_exchange_rate_amount", "\"Amount\" > 0");
                t.HasCheckConstraint("ck_rates_exchange_rate_rate", "\"Rate\" > 0");
                t.HasCheckConstraint("ck_rates_exchange_rate_source", "\"Source\" IN ('cnb', 'ecb')");
            });

            // The natural key a load upserts by (PRD L3), and the lookup "last rate on or before a date" (Q2).
            rate.HasIndex(static r => new { r.TenantId, r.Date, r.Source, r.Currency }).IsUnique();
            rate.HasIndex(static r => new { r.TenantId, r.Source, r.Currency, r.Date });
        });

        modelBuilder.Entity<FetchedFile>(file =>
        {
            file.ToTable("rates_fetched_files");
            file.HasKey(static f => new { f.Source, f.RequestedDate });
            file.Property(static f => f.Source).HasMaxLength(20);
            file.Property(static f => f.Body).IsRequired();
        });
    }
}
