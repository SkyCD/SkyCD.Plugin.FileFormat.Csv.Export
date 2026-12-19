[![License](https://img.shields.io/github/license/SkyCD/SkyCD.Plugin.FileFormat.Csv.Export?style=flat-square)](LICENSE)
[![Latest release](https://img.shields.io/github/v/release/SkyCD/SkyCD.Plugin.FileFormat.Csv.Export?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.Csv.Export/releases)
[![Build status](https://img.shields.io/github/actions/workflow/status/SkyCD/SkyCD.Plugin.FileFormat.Csv.Export/plugin-tests.yml?branch=main&style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.Csv.Export/actions/workflows/plugin-tests.yml?branch=main)
[![Downloads](https://img.shields.io/github/downloads/SkyCD/SkyCD.Plugin.FileFormat.Csv.Export/total?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.Csv.Export/releases)
[![SkyCD v3.0+](https://img.shields.io/badge/SkyCD-v3.0%2B-blue?style=flat-square)](https://github.com/SkyCD/SkyCD/releases)

# CSV Catalog and List Export

This plugin adds two export formats that save your SkyCD catalog as CSV files. CSV (Comma-Separated Values) is a plain-text format where each line holds one record and its fields are separated by commas, so the exported files open directly in spreadsheet applications such as [Excel](https://www.microsoft.com/en-us/microsoft-365/excel) and in any text editor. One format writes the whole catalog hierarchy as flat rows; the other writes a flat list of every entry in the open catalog. Values that spreadsheets would treat as formulas are written as plain text, so the files open safely.

## Installation

### From the SkyCD marketplace (recommended)

1. Open SkyCD and go to **Options → Plugins**.
2. Search for "CSV Catalog and List Export" in the marketplace and choose **Install**.
3. SkyCD activates the plugin; restart is not required.

### Manual installation

1. Download the latest `SkyCD.Plugin.FileFormat.Csv.Export.<version>.nupkg` from the [releases page](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.Csv.Export/releases).
2. A `.nupkg` file is a ZIP archive: extract it and copy the plugin files into a new folder under your SkyCD plugin folder (set under **Options → Plugins → Plugin folder**).
3. In **Options → Plugins**, rescan the plugin folder if SkyCD does not pick the plugin up.

## Usage

1. Open SkyCD and load a catalog.
2. Choose **File → Export...**.
3. In the save dialog, pick one of the two CSV file types and choose a location, for example `my-collection.csv`. The file is written there, and SkyCD remembers the format you used last.

The two formats write different views of the same data:

- **Catalog CSV export** (`skycd-csv`): every catalog entry becomes one row with the fixed columns `NodeId`, `ParentId`, `Kind` (`folder` or `file`), `Name` and `SizeBytes`. The folder hierarchy is preserved through the `ParentId` references, so the file acts as a flat export of the entire catalog.
- **Catalog List CSV export** (`skycd-csv-list`): one row per entry in the open catalog. The default columns are `Name`, `Path`, `Kind`, `SizeBytes`, `Modified`, `Description` and `Disk`. Sizes are written without thousands separators and timestamps as ISO-8601 dates. Empty fields are written as empty cells, and a literal empty text value is quoted so it stays distinguishable from a missing one.

Spreadsheet programs run cell content that starts with an equals sign, plus, minus or at sign as a formula. The export prefixes such values with an apostrophe, which makes them open as plain text and avoids unintended formula execution.

## API

Code that embeds this plugin can customize the list export beyond the defaults. `CsvListExportPlugin` accepts a `CsvListExportOptions` record:

- `Columns`: the columns to write, in order. Defaults to `Name`, `Path`, `Kind`, `SizeBytes`, `Modified`, `Description`, `Disk`.
- `Separator`: a single character, comma by default; semicolon and tab are supported.
- `EncodingName`: `utf-8` (with byte order mark, default), `utf-8-nobom`, or a Windows code page such as `windows-1252`.
- `IncludeHeader`: whether the first line holds the column names. Default `true`.
- `AllowFormulas`: write formula-looking values exactly as stored instead of prefixing them with an apostrophe. Default `false`.

## License

[MIT](LICENSE). Bundled dependencies retain their own licenses:

- [CsvHelper](third-party-licenses/CsvHelper) (MS-PL OR Apache-2.0)

## Contributing

- Report bugs and request features through [GitHub Issues](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.Csv.Export/issues).
- To add a feature or fix a bug, fork the repository and open a pull request against `main`.
- Development setup: the current .NET SDK and access to the SkyCD GitHub Packages feed. This repository builds from published packages only, so no SkyCD host checkout is needed.
- Build and test:
  ```sh
  dotnet build src/SkyCD.Plugin.FileFormat.Csv.Export/SkyCD.Plugin.FileFormat.Csv.Export.csproj -c Release
  dotnet test tests/SkyCD.Plugin.FileFormat.Csv.Export.Tests/SkyCD.Plugin.FileFormat.Csv.Export.Tests.csproj -c Release
  ```