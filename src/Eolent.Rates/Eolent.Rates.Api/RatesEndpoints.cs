using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Eolent.Kernel.AspNetCore;
using Eolent.Kernel.Errors;
using Eolent.Kernel.Manifests;
using Eolent.Rates.Application;
using Eolent.Rates.Contracts;
using Eolent.Rates.Domain;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Eolent.Rates.Api;

/// <summary>A rate as the API shows it.</summary>
public sealed record ExchangeRateResponse(Guid Id, DateOnly Date, string Source, string Currency, int Amount, decimal Rate, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

/// <summary>The envelope of the list (spec/api-conventions.md section 5).</summary>
public sealed record ExchangeRateListResponse(IReadOnlyList<ExchangeRateResponse> Items, string? NextCursor, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? TotalCount = null);

/// <summary>
/// The operations of the module, declared once with <c>EolentOperation</c>: the OpenAPI description and the manifest <c>operations</c> are generated from them.
/// </summary>
public static class RatesEndpoints
{
    /// <summary>The module's manifest name.</summary>
    public const string Module = "rates";

    private const string CursorPurpose = "rates-exchange-rates";
    private const string ReadPermission = "Rates.Rates.Read";

    private static readonly ListQuerySpec Spec = new()
    {
        Filterable = [new ListFilterSpec("date"), new ListFilterSpec("source"), new ListFilterSpec("currency")],
        Sortable = ["date"],
        DefaultSort = new ListSort("date", Descending: true),
    };

    /// <summary>Maps the operations of the module.</summary>
    public static IEndpointRouteBuilder MapEolentRates(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        endpoints.MapGet("/api/v1/exchange-rates", (Func<HttpContext, ExchangeRateService, ListCursorCodec, Task<IResult>>)ListAsync)
            .RequirePermission(ReadPermission)
            .EolentOperation(Module, "ratesExchangeRatesList", Tenancy.TenantScoped, "ExchangeRate", "The published exchange rates of the current tenant, newest first; filter[date], filter[source] and filter[currency] narrow them. Source: the CNB; European Central Bank rates are for information, not for transactions.")
            .EolentList(Spec)
            .Produces<ExchangeRateListResponse>(StatusCodes.Status200OK);
        endpoints.MapGet("/api/v1/exchange-rates/on/{date}", (Func<string, string?, string?, HttpContext, ExchangeRateService, Task<IResult>>)OnDateAsync)
            .RequirePermission(ReadPermission)
            .EolentOperation(Module, "ratesExchangeRatesOnDate", Tenancy.TenantScoped, "ExchangeRate", "The last rate of a currency published on or before the date, with its publication date; without source the first source of the tenant answers. 404 when there is none, also when the tenant's source setting lists none or an unknown id.")
            .WithQueryParameter("currency", "string", "The currency, ISO 4217.", required: true)
            .WithQueryParameter("source", "string", "The source, cnb or ecb; without it the first source of the tenant answers.")
            .Produces<ExchangeRateResponse>(StatusCodes.Status200OK);
        return endpoints;
    }

    private static ExchangeRateResponse Show(ExchangeRate r) => new(r.Id, r.Date, r.Source, r.Currency, r.Amount, r.Rate, r.CreatedAt, r.UpdatedAt);

    private static async Task<IResult> ListAsync(HttpContext context, ExchangeRateService service, ListCursorCodec codec)
    {
        var request = ListQueryParser.Parse(context.Request, Spec);
        if (request.Sort.Count > 1)
        {
            throw Invalid("sort");
        }

        var filter = new RateFilter(
            [.. Values(request, "date").Select(static v => TryDate(v, out var day) ? day : throw Invalid("filter[date]"))],
            [.. Values(request, "source").Select(static v => RateSources.All.Contains(v) ? v : throw Invalid("filter[source]"))],
            [.. Values(request, "currency").Select(static v => TryCurrency(v, out var code) ? code : throw Invalid("filter[currency]"))]);

        RatePosition? after = null;
        if (request.Cursor is not null)
        {
            var position = codec.Decode(CursorPurpose, request, request.Cursor);
            after = position is [var date, var source, var currency] && TryDate(date, out var day) ? new RatePosition(day, source, currency) : throw Invalid("cursor");
        }

        int? total = request.IncludeTotal ? await service.CountAsync(filter, context.RequestAborted).ConfigureAwait(false) : null;
        var page = await service.ListAsync(filter, request.Sort[0].Descending, after, request.Limit, context.RequestAborted).ConfigureAwait(false);
        string? next = null;
        if (page.HasMore)
        {
            var last = page.Items[^1];
            next = codec.Encode(CursorPurpose, request, [last.Date.ToString("O", CultureInfo.InvariantCulture), last.Source, last.Currency]);
        }

        return Results.Json(new ExchangeRateListResponse([.. page.Items.Select(Show)], next, total));
    }

    private static async Task<IResult> OnDateAsync(string date, string? currency, string? source, HttpContext context, ExchangeRateService service)
    {
        if (!TryDate(date, out var day))
        {
            throw Invalid("date");
        }

        if (currency is null || !TryCurrency(currency, out var code))
        {
            throw Invalid("currency");
        }

        if (source is not null && !RateSources.All.Contains(source))
        {
            throw Invalid("source");
        }

        var row = await service.FindRowAsync(day, code, source, context.RequestAborted).ConfigureAwait(false) ?? throw EolentException.NotFound();
        return Results.Json(Show(row));
    }

    private static IEnumerable<string> Values(ListRequest request, string property)
        => request.Equal.TryGetValue(property, out var values) ? values.Select(static v => Convert.ToString(v, CultureInfo.InvariantCulture) ?? string.Empty) : [];

    private static bool TryDate(string text, out DateOnly day) => DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out day);

    private static bool TryCurrency(string text, out string code)
    {
        code = text.ToUpperInvariant();
        return code.Length == 3 && code.All(char.IsAsciiLetterUpper);
    }

    private static EolentValidationException Invalid(string parameter) => new([ValidationItem.InvalidParameter(parameter)]);
}
