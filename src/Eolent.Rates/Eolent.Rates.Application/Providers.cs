using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Eolent.Rates.Application;

/// <summary>One currency of a published list.</summary>
public sealed record PublishedRate(string Currency, int Amount, decimal Rate);

/// <summary>A list as a source published it.</summary>
/// <param name="Date">The date the list itself carries, never the date it was asked for.</param>
/// <param name="Rates">Its rows.</param>
public sealed record PublishedList(DateOnly Date, IReadOnlyList<PublishedRate> Rates);

/// <summary>A source of rates: it fetches the public file and reads it. One implementation per source.</summary>
public interface IRatesProvider
{
    /// <summary>The source id.</summary>
    string Source { get; }

    /// <summary>The time zone of the source, in which the date of a run is read.</summary>
    TimeZoneInfo TimeZone { get; }

    /// <summary>The working days of the source: those on which it publishes.</summary>
    bool IsPublicationDay(DateOnly day);

    /// <summary>The file for <paramref name="requested"/>, as received. A source that serves only its latest list ignores the date.</summary>
    Task<string> FetchAsync(DateOnly requested, CancellationToken cancellationToken);

    /// <summary>Reads a file.</summary>
    /// <exception cref="RatesFormatException">The body is not a list of the source.</exception>
    PublishedList Parse(string body);
}

/// <summary>A source answered with something that is not its list (PRD L8).</summary>
public sealed class RatesFormatException : Exception
{
    /// <summary>Creates the exception.</summary>
    public RatesFormatException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception.</summary>
    public RatesFormatException()
    {
    }

    /// <summary>Creates the exception.</summary>
    public RatesFormatException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>The list of a working day is not published yet: the answer carries another date (PRD L5). The attempt fails, so the job tries again.</summary>
public sealed class RatesNotPublishedException : Exception
{
    /// <summary>Creates the exception.</summary>
    public RatesNotPublishedException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception.</summary>
    public RatesNotPublishedException()
    {
    }

    /// <summary>Creates the exception.</summary>
    public RatesNotPublishedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
