# Changelog

Every released version of the `Eolent.Rates*` packages, newest first. While the version is `0.x` a breaking change is allowed but must be recorded here (hub ADR 0004).

## Unreleased

## 0.2.0-alpha.20

**Upgrade from `0.2.0-alpha.19`:** this version needs the kernel `0.2.0-alpha.20` or later in the `0.2` minor. Raise the kernel (`EolentVersion` in an application made with `dotnet new eolent-saas`) and `Eolent.Rates` to `0.2.0-alpha.20` in `Directory.Packages.props`, then restore. There is no schema change and no change to the HTTP description.

- Released with every kernel release at the kernel's version (hub ADR 0024); the module itself did not change, it is built on the kernel `0.2.0-alpha.20`.

## 0.2.0-alpha.19

**Upgrade from `0.2.0-alpha.18`:** this version needs the kernel `0.2.0-alpha.19` or later in the `0.2` minor. Raise the kernel (`EolentVersion` in an application made with `dotnet new eolent-saas`) and `Eolent.Rates` to `0.2.0-alpha.19` in `Directory.Packages.props`, then restore. There is no schema change and no change to the HTTP description.

- Released with every kernel release at the kernel's version (hub ADR 0024); the module itself did not change, it is built on the kernel `0.2.0-alpha.19`.

## 0.2.0-alpha.18

**Upgrade from `0.2.0-alpha.17`:** this version needs the kernel `0.2.0-alpha.18` or later in the `0.2` minor. Raise the kernel (`EolentVersion` in an application made with `dotnet new eolent-saas`) and `Eolent.Rates` to `0.2.0-alpha.18` in `Directory.Packages.props`, then restore. There is no schema change and no change to the HTTP description.

- Released with every kernel release at the kernel's version (hub ADR 0024); the module itself did not change, it is built on the kernel `0.2.0-alpha.18`.

## 0.2.0-alpha.17

**Upgrade from `0.2.0-alpha.15`:** this version needs the kernel `0.2.0-alpha.17` or later in the `0.2` minor. Raise the kernel (`EolentVersion` in an application made with `dotnet new eolent-saas`) and `Eolent.Rates` to `0.2.0-alpha.17` in `Directory.Packages.props`, then restore. There is no schema change and no change to the HTTP description.

- Released with every kernel release at the kernel's version (hub ADR 0024); the module itself did not change, it is built on the kernel `0.2.0-alpha.17`.

## 0.2.0-alpha.15

**Upgrade from `0.2.0-alpha.14`:** this version needs the kernel `0.2.0-alpha.15` or later in the `0.2` minor. Raise the kernel (`EolentVersion` in an application made with `dotnet new eolent-saas`) and `Eolent.Rates` to `0.2.0-alpha.15` in `Directory.Packages.props`, then restore. There is no schema change and no change to the HTTP description.

- Released with every kernel release at the kernel's version (hub ADR 0024); the module itself did not change, it is built on the kernel `0.2.0-alpha.15`.

## 0.2.0-alpha.14

**Upgrade from `0.2.0-alpha.13`:** this version needs the kernel `0.2.0-alpha.14` or later in the `0.2` minor. Raise the kernel (`EolentVersion` in an application made with `dotnet new eolent-saas`) and `Eolent.Rates` to `0.2.0-alpha.14` in `Directory.Packages.props`, then restore. There is no schema change and no change to the HTTP description.

- Released with every kernel release at the kernel's version (hub ADR 0024); the module itself did not change, it is built on the kernel `0.2.0-alpha.14`.

## 0.2.0-alpha.13

**Upgrade from `0.2.0-alpha.9`:** this version needs the kernel `0.2.0-alpha.13` or later in the `0.2` minor. Raise the kernel (`EolentVersion` in an application made with `dotnet new eolent-saas`) and `Eolent.Rates` to `0.2.0-alpha.13` in `Directory.Packages.props`, then restore. There is no schema change and no change to the HTTP description.

- Released with every kernel release at the kernel's version (hub ADR 0024); the module itself did not change, it is built on the kernel `0.2.0-alpha.13`.

## 0.2.0-alpha.9

**First release:** the module has not been published before, so there is nothing to upgrade from. Add `Eolent.Rates` `0.2.0-alpha.9` to `Directory.Packages.props` of an application on the kernel `0.2.0-alpha.9` (`0.2` minor), then follow the README.

- The first version of the module: the two load jobs (`Rates.Cnb.Load`, `Rates.Ecb.Load`), the rates list and "rate on a date" operations, the lookup `IExchangeRateLookup`, on the kernel `0.2.0-alpha.9`.
