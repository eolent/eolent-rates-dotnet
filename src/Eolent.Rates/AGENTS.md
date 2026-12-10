# AGENTS.md: the Rates module

Read the repository's root `AGENTS.md` first. **The PRD (`docs/prd/rates.md`) and the ERD (`docs/erd/rates.md`) in the hub come first; the code follows them.** Every test names the requirement it proves with `[Trait("requirement", "L5")]`.

## What the module is

Published exchange rates of two sources, `cnb` and `ecb`, one copy per tenant. Two `perTenant` jobs load them; two operations and one lookup in Contracts read them. No rate is entered or changed by a person.

## Layout

| Project | Holds |
|---|---|
| `Eolent.Rates.Domain` | `ExchangeRate` |
| `Eolent.Rates.Contracts` | `IExchangeRateLookup`, the source ids |
| `Eolent.Rates.Application` | the load (`RatesLoader`), the provider and store interfaces, reading, the setting `Rates.Sources` |
| `Eolent.Rates.Infrastructure` | the EF model and stores, the cache of fetched files, the two source clients, the calendar `targetDays` |
| `Eolent.Rates.Api` | `module.json`, `RatesModule`, the two jobs, the endpoints |

## How a load works (rules that are easy to break)

- The date asked for is the date of the run's occurrence **in the zone of the source**. The date stored is always the one the file carries.
- A tenant whose `Rates.Sources` does not name the source: the run succeeds, nothing is called.
- The file carries the requested date: its rows are upserted by (date, source, currency); an unchanged row is not touched, so a rerun writes no audit entry.
- Another date on a day without a publication: success, nothing stored. On a publication day: `RatesNotPublishedException`, so the attempt fails and the job retries (8 attempts, backoff `PT15M`).
- **Corrections of a published list are not picked up** (PRD section 8, out of scope): the published file of a source and day is kept and every later run, of every tenant, reads it.
- The cache (`rates_fetched_files`) keeps only a published file: the list of the requested day, or the earlier list on a day without a publication. Never keep anything else, or a late publication is never seen. It is not an entity and holds no tenant data.
- A row that cannot be stored as published (more than 6 decimals, amount or rate not above 0, a currency twice) fails the whole attempt. Nothing is rounded.
- The ECB file has the latest list only. A missed run of an earlier day that is caught up after a newer publication fails; the day's rates are not loaded.
- `Rates.Sources` cannot be refused when it is written (the kernel has no check of setting values yet): an unknown id fails the load runs, with the id in the run's error. A reader who names no source is then told there is no rate (`null`, `404`).

## Adding a source

A provider (`IRatesProvider`) with a recorded answer and a parser test, its client registration and job in `RatesModule`, the job and base-address setting in `module.json`, the id in `RateSources.All` and in the check constraint of `RatesModel`, and the PRD first.

## Tests

`dotnet test --filter "Category!=Database"` uses recorded answers (`tests/Eolent.Rates.Tests/Recorded`); no test calls a bank. `--filter "Database=postgresql"` and `"Database=sqlserver"` need Docker. The manual live check, never run by CI: `EOLENT_RATES_LIVE=1 dotnet test --filter Category=Live`.
