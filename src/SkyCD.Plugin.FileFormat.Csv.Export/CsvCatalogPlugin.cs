using SkyCD.SDK.Services;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Capabilities.FileFormats;

namespace SkyCD.Plugin.FileFormat.Csv.Export;

public sealed class CsvCatalogPlugin : IFileExporter
{
    private static readonly string[] HeaderColumns = ["NodeId", "ParentId", "Kind", "Name", "SizeBytes"];
    public FileFormatDescriptor SupportedFormat =>
        new(
            FormatId: "skycd-csv",
            DisplayName: "Catalog CSV export",
            Extensions: [".csv"],
            MimeTypes: ["text/csv"],
            CanRead: false,
            CanWrite: true);

    public async Task<IReadOnlyList<FileFormatDataLossItem>> AssessDataLossAsync(string fileName,
        ICatalogReadRepository catalog,
        CancellationToken cancellationToken = default)
    {
        var records = catalog.ReadDocumentsAsync(cancellationToken);
        var entries = await records.Select(ToLossEntry).ToArrayAsync(cancellationToken);
        var request = new FileFormatDataLossRequest(SupportedFormat.FormatId, fileName, entries, [], "en");
        var items = FileFormatDataLossAssessmentBuilder.AssessEntries(request,
            FileFormatEntryFieldSupport.Id | FileFormatEntryFieldSupport.ParentId |
            FileFormatEntryFieldSupport.Kind | FileFormatEntryFieldSupport.Size);
        var affected = entries.Where(static entry => entry.ContentsState != nameof(CatalogRecordContentsState.Known))
            .ToArray();
        if (affected.Length == 0)
        {
            return items;
        }

        var sample = string.Join(", ", affected.Select(static entry => entry.Name)
            .Where(static name => !string.IsNullOrWhiteSpace(name)).Take(3));
        return [
            .. items,
            new(FileFormatDataLossCategories.Entries, FileFormatDataLossFields.ContentsState,
                affected.Length, sample.Length == 0 ? null : sample)
        ];
    }

    private static FileFormatDataLossEntry ToLossEntry(CatalogRecord record) =>
        new(record.Id, record.ParentId, record.Name, record.Kind.ToString(), record.Size, record.Status,
            record.Properties.ToDictionary(static pair => pair.Key, static _ => (string?)null))
        {
            ContentsState = record.ContentsState.ToString()
        };

    public async Task<long> WriteAsync(string destinationPath, ICatalogReadRepository catalog,
        IReadOnlyDictionary<string, object?>? metadata = null, CancellationToken cancellationToken = default)
    {
        var records = catalog.ReadDocumentsAsync(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        long bytesWritten;
        await using (var output = new FileStream(destinationPath, FileMode.CreateNew, FileAccess.Write,
                         FileShare.None, bufferSize: 4096, useAsync: true))
        {
            await using var writer = new StreamWriter(output,
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), leaveOpen: true);
            await writer.WriteLineAsync(string.Join(",", HeaderColumns).AsMemory(), cancellationToken);

            await foreach (var record in records.WithCancellation(cancellationToken))
            {
                var values = string.Join(",", EscapeCsv(record.Id), EscapeCsv(record.ParentId),
                    record.Kind.ToString().ToLowerInvariant(), EscapeCsv(record.Name),
                    record.Size.ToString(CultureInfo.InvariantCulture));
                await writer.WriteLineAsync(values.AsMemory(), cancellationToken);
            }

            await writer.FlushAsync(cancellationToken);
            bytesWritten = output.Length;
        }

        return bytesWritten;
    }

    private static string EscapeCsv(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var escaped = value.Replace("\"", "\"\"", StringComparison.Ordinal);
        return escaped.Contains(',') || escaped.Contains('"') || escaped.Contains('\n') || escaped.Contains('\r')
            ? $"\"{escaped}\""
            : escaped;
    }
}
