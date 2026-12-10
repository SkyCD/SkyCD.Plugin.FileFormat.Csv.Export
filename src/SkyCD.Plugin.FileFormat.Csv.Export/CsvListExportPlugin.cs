using SkyCD.SDK.Capabilities.Properties;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CsvHelper;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Capabilities.FileFormats;
using SkyCD.Text.Encodings;
using SkyCD.Plugin.ExportFormatting;
using SkyCD.Plugin.FileFormat.Csv.Export.Exceptions;
using SkyCD.Plugin.FileFormat.Csv.Export.Models;

namespace SkyCD.Plugin.FileFormat.Csv.Export;

/// <summary>
/// Export-only catalog-list CSV writer (format id <c>skycd-csv-list</c>).
/// Writes the current list/result set with selectable ordered columns, a configurable
/// one-character separator, explicit encodings, an optional header row, RFC 4180 quoting
/// and CRLF line endings. Sizes render culture-invariantly, timestamps as ISO-8601,
/// nulls as empty fields, and spreadsheet-formula-looking values are neutralized unless
/// the request explicitly opts into raw mode. Rows stream through the writer so large
/// exports never load the full result set into memory.
/// </summary>
public sealed class CsvListExportPlugin : IFileExporter
{
    public static readonly IReadOnlyList<string> DefaultColumns =
        ["Name", "Path", "Kind", "SizeBytes", "Modified", "Description", "Disk"];

    private static readonly Dictionary<string, string[]> ColumnAliases =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["Name"] = ["name"],
            ["Path"] = ["path", "fullpath", "relativepath", "full_path"],
            ["Kind"] = ["kind", "type", "entrykind"],
            ["SizeBytes"] = ["sizebytes", "size"],
            ["Modified"] = ["modified", "modifiedutc", "lastmodified", "lastmodifiedutc", "date", KnownPropertyKeys.LastWriteTime],
            ["Description"] = ["description", "comment", "info"],
            ["Disk"] = ["disk", "media", "medianame", "diskname"]
        };

    private static readonly char[] FormulaTriggers = ['=', '+', '-', '@'];

    // Sentinel returned by FormatValue to indicate "write this as a quoted empty field".
    private const string QuotedEmptySentinel = "\x00EMPTY\x00";

    public FileFormatDescriptor SupportedFormat =>
        new(
            FormatId: "skycd-csv-list",
            DisplayName: "Catalog List CSV export (*.csv)",
            Extensions: [".csv"],
            MimeTypes: ["text/csv"],
            CanRead: false,
            CanWrite: true);

    public async Task<IReadOnlyList<FileFormatDataLossItem>> AssessDataLossAsync(string fileName,
        IAsyncEnumerable<CatalogRecord> records,
        CancellationToken cancellationToken = default)
    {
        var entries = await records.Select(ToLossEntry).ToArrayAsync(cancellationToken);
        var request = new FileFormatDataLossRequest(SupportedFormat.FormatId, fileName, entries, [], "en");
        var items = FileFormatDataLossAssessmentBuilder.AssessEntries(request,
            FileFormatEntryFieldSupport.Kind | FileFormatEntryFieldSupport.Size);
        return items;
    }

    private static FileFormatDataLossEntry ToLossEntry(CatalogRecord record) =>
        new(record.Id, record.ParentId, record.Name, record.Kind.ToString(), record.Size, record.Status,
            record.Properties.ToDictionary(static pair => pair.Key, static _ => (string?)null));

    public Task<long> WriteAsync(string destinationPath, IAsyncEnumerable<CatalogRecord> records,
        IReadOnlyDictionary<string, object?>? metadata = null, CancellationToken cancellationToken = default) =>
        WriteAsync(destinationPath, records, new CsvListExportOptions(), cancellationToken);

    /// <summary>Writes the record stream using the selected list export settings.</summary>
    public async Task<long> WriteAsync(string destinationPath, IAsyncEnumerable<CatalogRecord> records,
        CsvListExportOptions export,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var encoding = ResolveEncoding(export.EncodingName);
        ValidateSeparator(export.Separator);
        var columns = export.Columns is { Count: > 0 } ? export.Columns.ToArray() : DefaultColumns;
        var options = new CsvWriterOptions
        {
            Separator = export.Separator,
            NewLine = "\r\n",
            Mode = CsvMode.Rfc4180,
            Quoting = CsvQuoting.WhenNeededOrWhitespace,
            Injection = CsvInjection.None,
            WriteByteOrderMark = false,
            HasHeader = false
        };

        long bytesWritten;
        await using (var output = new FileStream(destinationPath, FileMode.CreateNew, FileAccess.Write,
                         FileShare.None, bufferSize: 4096, useAsync: true))
        {
            await using var streamWriter = new StreamWriter(output, encoding, leaveOpen: true);
            await using var csvWriter = CsvWriter.Create(streamWriter, options, leaveOpen: true);
            if (export.IncludeHeader)
            {
                foreach (var column in columns)
                {
                    csvWriter.WriteField(column);
                }

                await csvWriter.EndRecordAsync();
            }

            await foreach (var row in records.WithCancellation(cancellationToken))
            {
                cancellationToken.ThrowIfCancellationRequested();
                foreach (var column in columns)
                {
                    var field = FormatValue(ResolveValue(row, column), column, export);
                    csvWriter.WriteField(ReferenceEquals(field, QuotedEmptySentinel) ? string.Empty : field ?? string.Empty,
                        ReferenceEquals(field, QuotedEmptySentinel) ? CsvQuoting.Always : CsvQuoting.WhenNeededOrWhitespace);
                }

                await csvWriter.EndRecordAsync();
            }

            await csvWriter.FlushAsync();
            await streamWriter.FlushAsync(cancellationToken);
            bytesWritten = output.Length;
        }

        return bytesWritten;
    }

    private static object? ResolveValue(CatalogRecord record, string column)
    {
        var normalized = column.ToLowerInvariant();
        switch (normalized)
        {
            case "name":
                return record.Name;
            case "path" when record.Path is not null:
                return record.Path;
            case "kind":
                return record.Kind.ToString().ToLowerInvariant();
            case "type":
                return record.Kind.ToString();
            case "size":
            case "sizebytes":
                return record.Size;
            case "id":
            case "nodeid":
                return record.Id;
            case "parentid":
                return record.ParentId;
            case "status":
                return record.Status;
            case "childrencount":
                return record.ChildrenCount;
            case "contentsstate":
                return record.ContentsState.ToString();
        }

        var properties = record.Properties;
        if (TryReadProperty(properties, column, out var value))
        {
            return value;
        }

        if (ColumnAliases.TryGetValue(column, out var aliases))
        {
            foreach (var alias in aliases.Where(alias => !alias.Equals(column, StringComparison.OrdinalIgnoreCase)))
            {
                if (TryReadProperty(properties, alias, out value))
                {
                    return value;
                }
            }
        }

        return null;
    }

    private static bool TryReadProperty(IReadOnlyDictionary<string, object?> properties, string name, out object? value)
    {
        if (!properties.TryGetValue(name, out value))
        {
            var match = properties.FirstOrDefault(property => property.Key.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (match.Key is null)
            {
                return false;
            }

            value = match.Value;
        }

        if (value is JsonElement json)
        {
            value = json.ValueKind switch
            {
                JsonValueKind.Null or JsonValueKind.Undefined => null,
                JsonValueKind.String => json.GetString(),
                JsonValueKind.True => bool.TrueString,
                JsonValueKind.False => bool.FalseString,
                _ => json.GetRawText()
            };
        }

        return true;
    }

    /// <summary>
    /// Converts a row value to the string to be written. Returns:
    /// <list type="bullet">
    /// <item><see langword="null"/> for a null value (written as empty unquoted)</item>
    /// <item><see cref="QuotedEmptySentinel"/> for an empty-string value (written as quoted <c>""</c>)</item>
    /// <item>A non-empty string — possibly prefixed with <c>'</c> for formula neutralization —
    /// to be passed to CsvHelper, which applies RFC 4180 quoting as needed.</item>
    /// </list>
    /// </summary>
    private static string? FormatValue(object? value, string column, CsvListExportOptions export)
    {
        if (value is null)
        {
            return null;
        }

        var text = column.Equals("SizeBytes", StringComparison.OrdinalIgnoreCase)
            ? ExportValueFormatting.FormatSize(value, null)
            : column.Equals("Modified", StringComparison.OrdinalIgnoreCase)
                ? ExportValueFormatting.FormatTimestamp(value, null)
                : ExportValueFormatting.ToDisplayText(value);
        if (text is null)
        {
            return null;
        }

        if (text.Length == 0)
        {
            // Quoted empty distinguishes a literal empty string from a null field.
            return QuotedEmptySentinel;
        }

        if (!export.AllowFormulas && StartsLikeFormula(text))
        {
            text = "'" + text;
        }

        return text;
    }

    private static bool StartsLikeFormula(string text)
    {
        for (var i = 0; i < text.Length; i++)
        {
            var current = text[i];
            if (current is ' ' or '\t')
            {
                continue;
            }

            return FormulaTriggers.Contains(current);
        }

        return false;
    }

    private static Encoding ResolveEncoding(string name)
    {
        var normalized = (name ?? string.Empty).Trim().ToLowerInvariant();
        return normalized switch
        {
            "utf-8" or "utf8" => new UTF8Encoding(encoderShouldEmitUTF8Identifier: true),
            "utf-8-nobom" or "utf8-nobom" or "utf-8-no-bom" => new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            "windows-1252" or "cp1252" or "1252" => ResolveCodePage(1252),
            "windows-1250" or "cp1250" or "1250" => ResolveCodePage(1250),
            "windows-1251" or "cp1251" or "1251" => ResolveCodePage(1251),
            _ => throw new CsvListExportException($"Unsupported CSV encoding '{name}'.")
        };
    }

    private static Encoding ResolveCodePage(int codePage)
    {
        try
        {
            return LegacyEncoding.Get(codePage);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
        {
            throw new CsvListExportException($"Code page {codePage} is not available on this platform.");
        }
    }

    private static void ValidateSeparator(char separator)
    {
        if (separator is '"' or '\r' or '\n' or '\0')
        {
            throw new CsvListExportException("Separator must be a single character other than a quote or line break.");
        }
    }
}
