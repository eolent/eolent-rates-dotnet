# Eolent.Rates

The **Rates** add-on module of [Eolent](https://github.com/eolent/eolent): the published exchange rates of the Czech National Bank (`cnb`) and the European Central Bank (`ecb`), loaded by a scheduled job into each tenant, with "the rate of a currency on a date" for people and for other modules. It is also the sample of a module that calls an outside service.

It is an add-on, not part of the kernel (hub ADR 0013): built on the released `Eolent.Kernel*` packages, exactly as a module of your own application would be. The screens are [eolent-rates-react](https://github.com/eolent/eolent-rates-react). **Nothing is published yet.**

## Use it in an application

At the same version as the kernel the application uses, with the jobs and settings modules installed:

```xml
<!-- Directory.Packages.props -->
<PackageVersion Include="Eolent.Rates" Version="0.2.0-alpha.15" />

<!-- the host project -->
<PackageReference Include="Eolent.Rates" />
```

```csharp
modules.AddModule(new RatesModule());   // inside AddEolent, next to JobsModule and SettingsModule
// with the services: AddEolentJobs(), AddEolentSettings(), AddEolentListQueries()
app.MapEolentRates();                   // next to the other Map calls
```

Give the application's context the module's model (`new RatesModel()` in the list of `IModuleModel`s) and add a migration: the module ships none.

| Setting | Level | Default | |
|---|---|---|---|
| `Rates.Sources` | tenant | `cnb` | comma-separated: `cnb`, `ecb` |
| `Rates.Cnb.BaseAddress` | deployment | `https://www.cnb.cz/` | point a test or staging system elsewhere |
| `Rates.Ecb.BaseAddress` | deployment | `https://www.ecb.europa.eu/` | |

| Job | When |
|---|---|
| `Rates.Cnb.Load` | 15:00 Europe/Prague on Czech working days |
| `Rates.Ecb.Load` | 16:30 Europe/Berlin on TARGET business days |

## API

- `GET /api/v1/exchange-rates` with `filter[date]`, `filter[source]`, `filter[currency]`, `sort=date` or `-date` (newest first by default).
- `GET /api/v1/exchange-rates/on/{date}?currency=EUR&source=cnb`: the last rate published on or before the date; `source` defaults to the first of the tenant's sources; `404` when there is none, also when `Rates.Sources` lists no source or an unknown id.

Both need `Rates.Rates.Read`. The description is [`openapi/rates.v1.json`](openapi/rates.v1.json).

A published list is fetched once and kept: **a correction a source publishes later for the same day is not picked up** (out of scope, PRD section 8).

## Sources and attribution

Show the source with every rate. **Source: the CNB** (the information is reused with the source stated and the data unaltered). **Source: European Central Bank; rates are for information, not for transactions.**

## Work on it

```bash
dotnet build                                          # warnings are errors
dotnet test --filter "Category!=Database"             # recorded answers, no call to a bank
dotnet test --filter "Database=postgresql"            # on a real PostgreSQL (Docker)
dotnet test --filter "Database=sqlserver"             # and on SQL Server (Docker; accepts Microsoft's image licence)
EOLENT_RATES_LIVE=1 dotnet test --filter Category=Live   # by hand only: calls the real services
```

The live check was last run by hand on 2026-12-15 against the real CNB: the list for that day (30 rows, EUR for 1 unit) was fetched and read by `CnbRatesProvider`. It covers fetching and reading a list only, not the scheduled job, the database or the API; CI never runs it. Run it again when the CNB changes its file.

See [`AGENTS.md`](AGENTS.md) and [`src/Eolent.Rates/AGENTS.md`](src/Eolent.Rates/AGENTS.md). Licence: Apache-2.0.
