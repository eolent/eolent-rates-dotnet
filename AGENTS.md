# AGENTS.md

Guidance for AI coding agents (and humans) working in this repository.

## What this repository is

The C# implementation of the **Rates** add-on module of Eolent (hub [ADR 0013](https://github.com/eolent/eolent/blob/main/docs/adr/0013-add-on-modules.md)). The specification lives in the hub, [eolent/eolent](https://github.com/eolent/eolent): the PRD `docs/prd/rates.md`, the ERD `docs/erd/rates.md`, the API conventions and the ADRs. When this code and the specification disagree, the specification wins, and the fix is a pull request in one of the two repositories, not a silent difference.

The kernel is not here: this repository uses the released `Eolent.Kernel*` packages from nuget.org (from [eolent-dotnet](https://github.com/eolent/eolent-dotnet)). Something the module needs from the kernel is a change in eolent-dotnet first, released, then taken here by raising `EolentKernelVersion`.

Read the module's guide too: [`src/Eolent.Rates/AGENTS.md`](src/Eolent.Rates/AGENTS.md).

## Layout

```
src/Eolent.Rates/          the module: five layer projects and the package Eolent.Rates
tests/Eolent.Rates.Tests   its tests, the architecture rules, the data contract on real databases, the recorded answers
openapi/rates.v1.json      the OpenAPI description (golden file; eolent-rates-react generates its types from it)
build/                     the package checks and the release gate, as in the kernel
```

After changing an endpoint run the tests with `EOLENT_UPDATE_MANIFESTS=1`, build, run them again, then with `EOLENT_UPDATE_OPENAPI=1`, and commit both files.

## Versions

One version for every package of this repository (`<Version>` in `Directory.Build.props`), and the `version` of `module.json` equals it. Eolent has one version for all of its parts (hub ADR 0024).

## Rules

1. Warnings are errors. Do not suppress an analyzer to make the build pass. Run `dotnet format` before pushing.
2. A new NuGet dependency must be permissive (hub ADR 0005); its version goes into `Directory.Packages.props` only.
3. Sign off every commit (`git commit -s`).
4. Never commit secrets or personal data. Sample data uses invented names and the domains `example.com`, `*.example` and `*.test`.
5. This repository is public. A file, test or commit message names no customer, employer, internal project or private repository, and holds no path of a machine.
6. Before you build a new feature, check the hub's [list of planned commercial add-ons](https://github.com/eolent/eolent/blob/main/docs/free-and-commercial.md#planned-commercial-add-ons). A feature on it is not added to the open-source repositories; tell the person you work for instead (hub [ADR 0028](https://github.com/eolent/eolent/blob/main/docs/adr/0028-commercial-features-and-contributions.md)). If you cannot read the list, ask that person before you build the feature.
