# SkyCD.Plugin.FileFormat.Csv.Export

Adds two export-only CSV formats to SkyCD 3.0: **Catalog CSV** (`skycd-csv`) writes the catalog
hierarchy as flat rows, and **Catalog List CSV** (`skycd-csv-list`) writes the current list with
selectable columns, separator, encoding and header options. Spreadsheet-formula values are
neutralized unless raw mode is requested.

Install **CSV Catalog and List Export** from **Options → Plugins → Browse** and restart SkyCD.

To build, install the .NET 10 SDK and configure the SkyCD GitHub Packages source with a
credential that has `read:packages` access.

The project and its assets live under `src/SkyCD.Plugin.FileFormat.Csv.Export/`.

```sh
dotnet restore src/SkyCD.Plugin.FileFormat.Csv.Export/SkyCD.Plugin.FileFormat.Csv.Export.csproj --locked-mode
dotnet pack src/SkyCD.Plugin.FileFormat.Csv.Export/SkyCD.Plugin.FileFormat.Csv.Export.csproj -c Release --no-restore
```

## Standalone tests

~~~sh
dotnet test tests/SkyCD.Plugin.FileFormat.Csv.Export.Tests/SkyCD.Plugin.FileFormat.Csv.Export.Tests.csproj -c Release
~~~

## Host integration tests

The **SkyCD host integration** workflow runs on pull requests and can also be started from the
Actions tab. It builds this checkout and runs the corresponding SkyCD host tests.

To run locally, check out SkyCD beside this repository. From this repository:

```sh
pwsh -File ../SkyCD/tools/scripts/ci/test-standalone-plugin.ps1 -PluginProject src/SkyCD.Plugin.FileFormat.Csv.Export/SkyCD.Plugin.FileFormat.Csv.Export.csproj
```

## Releases

After a version bump merges, tag the commit with the package version prefixed by `v`. GitHub
Actions builds the package, publishes it to GitHub Packages, and attaches it to the GitHub
Release. The Pages workflow regenerates the marketplace manifest and the NuGet registration feed
from published releases.

[Marketplace manifest](https://skycd.github.io/SkyCD.Plugin.FileFormat.Csv.Export/plugins.json) · [NuGet service index](https://skycd.github.io/SkyCD.Plugin.FileFormat.Csv.Export/index.json)
