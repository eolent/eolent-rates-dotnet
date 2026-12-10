using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Eolent.Kernel.Data;
using Eolent.Rates.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Eolent.Rates.Infrastructure;

/// <summary>
/// The cache of fetched files in the application's database. It is a singleton: runs of several tenants in one instance wait for one fetch (PRD L7); two instances that fetch at the same moment cost one call
/// more, and the primary key keeps one row. Each access has a context of its own, so a lost insert leaves nothing behind in the run's context.
/// </summary>
public sealed class EfFetchedFiles : IFetchedFiles
{
    private readonly IServiceScopeFactory _scopes;
    private readonly TimeProvider _time;
    private readonly ConcurrentDictionary<(string Source, DateOnly Requested), SemaphoreSlim> _gates = new();

    /// <summary>Creates the cache.</summary>
    public EfFetchedFiles(IServiceScopeFactory scopes, TimeProvider time)
    {
        _scopes = scopes;
        _time = time;
    }

    /// <inheritdoc />
    public async Task<string> GetOrFetchAsync(string source, DateOnly requested, Func<CancellationToken, Task<string>> fetch, Func<string, bool> keep, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(fetch);
        ArgumentNullException.ThrowIfNull(keep);
        var gate = _gates.GetOrAdd((source, requested), static _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (await ReadAsync(source, requested, cancellationToken).ConfigureAwait(false) is { } stored)
            {
                return stored;
            }

            var body = await fetch(cancellationToken).ConfigureAwait(false);
            return keep(body) ? await StoreAsync(source, requested, body, cancellationToken).ConfigureAwait(false) : body;
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<string?> ReadAsync(string source, DateOnly requested, CancellationToken cancellationToken)
    {
        await using var scope = _scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<EolentDbContext>().Set<FetchedFile>().AsNoTracking()
            .Where(f => f.Source == source && f.RequestedDate == requested).Select(static f => f.Body).FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<string> StoreAsync(string source, DateOnly requested, string body, CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = _scopes.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<EolentDbContext>();
            context.Set<FetchedFile>().Add(new FetchedFile { Source = source, RequestedDate = requested, Body = body, FetchedAt = _time.GetUtcNow() });
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return body;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Another instance inserted first: the stored body answers. Any other failure leaves no row and is passed on.
            if (await ReadAsync(source, requested, cancellationToken).ConfigureAwait(false) is { } stored)
            {
                return stored;
            }

            throw;
        }
    }
}
