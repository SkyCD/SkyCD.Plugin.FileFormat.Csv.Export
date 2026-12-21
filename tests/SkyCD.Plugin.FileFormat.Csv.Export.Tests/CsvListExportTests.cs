using SkyCD.Testing;
using SkyCD.SDK.Database.Catalog.Items;
using SkyCD.SDK.Database.Catalog.Properties;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.FileFormat.Csv.Export.Exceptions;
using SkyCD.Plugin.FileFormat.Csv.Export.Models;

using SkyCD.SDK.FileFormats.Reading;
using SkyCD.SDK.FileFormats.Writing;
using Xunit;

namespace SkyCD.Plugin.FileFormat.Csv.Export.Tests;

public sealed class CsvListExportTests : IDisposable
{
    private readonly DirectoryInfo workspace = Directory.CreateTempSubdirectory("skycd-list-csv-");

    public void Dispose() => workspace.Delete(recursive: true);

    private static CatalogItem Row(string name, string? path, long size, object? modified = null,
        string? description = null, string? disk = null) =>
        new(name, name, CatalogItemKind.File)
        {
            Path = path,
            Size = size,
            Properties = new SkyCD.SDK.Database.Catalog.Properties.PropertiesCollection
            {
                [KnownPropertyKeys.LastWriteTime] = modified,
                [KnownPropertyKeys.Description] = description,
                [KnownPropertyKeys.VolumeLabel] = disk
            }
        };

    private async Task<byte[]> ExportAsync(IEnumerable<CatalogItem> records, CsvListExportOptions? options = null)
    {
        var path = Path.Combine(workspace.FullName, Guid.NewGuid().ToString("N") + ".csv");
        var plugin = new CsvListExportPlugin(new RecordingTranslationService());
        var length = options is null
            ? await plugin.WriteAsync(path, new InMemoryCatalogRepository(records))
            : await plugin.WriteAsync(path, new InMemoryCatalogRepository(records), options);
        var bytes = await File.ReadAllBytesAsync(path);
        Assert.Equal(bytes.LongLength, length);
        return bytes;
    }

    private async Task<string[]> ExportLinesAsync(IEnumerable<CatalogItem> records, CsvListExportOptions? options = null)
    {
        var bytes = await ExportAsync(records, options);
        return Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF').Split("\r\n", StringSplitOptions.None);
    }

    [Fact]
    public void SupportedFormatExposesOnlyTheExporterRole()
    {
        var plugin = new CsvListExportPlugin(new RecordingTranslationService());
        Assert.IsAssignableFrom<IFileExporterCapability>(plugin);
        Assert.IsNotAssignableFrom<IFileReaderCapability>(plugin);
        Assert.Equal("skycd-csv-list", plugin.SupportedFormat.FormatId);
        Assert.Contains(".csv", plugin.SupportedFormat.Extensions);
        Assert.False(plugin.SupportedFormat.CanRead);
        Assert.True(plugin.SupportedFormat.CanWrite);
    }

    [Fact]
    public async Task DefaultsWriteHeaderBomInvariantSizeAndIsoTimestamp()
    {
        var bytes = await ExportAsync([Row("readme.txt", "Disc A / readme.txt", 512,
            new DateTimeOffset(2024, 1, 5, 10, 1, 0, TimeSpan.Zero), "docs", "Disc A")]);
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes[..3]);
        Assert.Equal("Name,Path,Kind,SizeBytes,Modified,Description,Disk\r\n" +
            "readme.txt,Disc A / readme.txt,file,512,2024-01-05T10:01:00.0000000+00:00,docs,Disc A\r\n",
            Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF'));
    }

    [Fact]
    public async Task SelectedColumnsAndRecordsMaintainTheirInputOrder()
    {
        var lines = await ExportLinesAsync([Row("b.txt", "D / b.txt", 2, disk: "D"),
            Row("a.txt", "D / a.txt", 1, disk: "D")],
            new CsvListExportOptions { Columns = ["Disk", "Name", "SizeBytes"] });

        Assert.Equal(["Disk,Name,SizeBytes", "D,b.txt,2", "D,a.txt,1", ""], lines);
    }

    [Fact]
    public async Task QuotesSeparatorsQuotesLineBreaksAndEdgeSpaces()
    {
        var lines = await ExportLinesAsync(
            [Row("a,b.txt", null, 1, description: "line1\nline2"), Row("q\"q.txt", null, 1, description: " padded "),
                Row("plain.txt", null, 1, description: "a\rb")],
            new CsvListExportOptions { Columns = ["Name", "Description"] });

        Assert.Equal("\"a,b.txt\",\"line1\nline2\"", lines[1]);
        Assert.Equal("\"q\"\"q.txt\",\" padded \"", lines[2]);
        Assert.Equal("plain.txt,\"a\rb\"", lines[3]);
    }

    [Fact]
    public async Task FormulaValuesAreNeutralizedUnlessRawModeIsSelected()
    {
        CatalogItem[] records = [Row("=2+2", null, 1), Row("@SUM(A1)", null, 1), Row("-5", null, 1)];
        var options = new CsvListExportOptions { Columns = ["Name"] };
        Assert.Equal(["Name", "'=2+2", "'@SUM(A1)", "'-5", ""], await ExportLinesAsync(records, options));
        Assert.Equal(["Name", "=2+2", "@SUM(A1)", "-5", ""],
            await ExportLinesAsync(records, options with { AllowFormulas = true }));
    }

    [Fact]
    public async Task NullAndEmptyAndUnknownColumnsRemainDistinct()
    {
        var lines = await ExportLinesAsync([Row("track", null, 0, description: string.Empty)],
            new CsvListExportOptions { Columns = ["Path", "Description", "Unknown"] });
        Assert.Equal(",\"\",", lines[1]);
    }

    [Fact]
    public async Task BuiltInColumnsIgnoreAlternateProperties()
    {
        var record = Row("track", null, 0) with
        {
            Properties = new SkyCD.SDK.Database.Catalog.Properties.PropertiesCollection
            {
                ["Path"] = "/wrong-path",
                ["fullpath"] = "/wrong-full-path",
                ["date"] = "2024-01-05",
                [KnownPropertyKeys.Comment] = "a comment",
                ["media"] = "a media name",
                ["custom_field"] = "custom value"
            }
        };
        var options = new CsvListExportOptions
        {
            Columns = ["Path", "Modified", "Description", "Disk", "custom_field"]
        };

        var lines = await ExportLinesAsync([record], options);

        Assert.Equal(",,,,custom value", lines[1]);
    }

    [Fact]
    public async Task SelectedEncodingsPreserveTheirPreambleAndLegacyBytes()
    {
        CatalogItem[] records = [Row("café.txt", null, 1)];
        var noBom = await ExportAsync(records, new CsvListExportOptions { EncodingName = "utf-8-nobom" });
        Assert.False(noBom.AsSpan().StartsWith(new byte[] { 0xEF, 0xBB, 0xBF }));
        var latin = await ExportAsync(records, new CsvListExportOptions { EncodingName = "windows-1252" });
        Assert.Contains((byte)0xE9, latin);
    }

    [Theory]
    [InlineData(';', "\"a;b\";x\ty")]
    [InlineData('\t', "a;b\t\"x\ty\"")]
    public async Task SelectedDelimiterControlsQuoting(char separator, string expected)
    {
        var lines = await ExportLinesAsync([Row("a;b", null, 1, description: "x\ty")],
            new CsvListExportOptions { Columns = ["Name", "Description"], Separator = separator });
        Assert.Equal(expected, lines[1]);
    }

    [Theory]
    [InlineData("ebcdic", ',', "encoding")]
    [InlineData("utf-8", '"', "separator")]
    public async Task InvalidOptionsDoNotCreateOutput(string encoding, char separator, string message)
    {
        var path = Path.Combine(workspace.FullName, "invalid.csv");
        var exception = await Assert.ThrowsAnyAsync<CsvListExportException>(() => new CsvListExportPlugin(new RecordingTranslationService()).WriteAsync(
            path, new InMemoryCatalogRepository(),
            new CsvListExportOptions { EncodingName = encoding, Separator = separator }));
        Assert.Contains(message, exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.False(File.Exists(path));
    }

    [Fact]
    public async Task SizesAndTimestampsAreCultureInvariant()
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            var lines = await ExportLinesAsync([Row("huge.iso", null, 5_000_000_000L,
                new DateTime(2024, 1, 5, 10, 1, 0))], new CsvListExportOptions { Columns = ["SizeBytes", "Modified"] });
            Assert.Equal("5000000000,2024-01-05T10:01:00.0000000+00:00", lines[1]);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public async Task UnicodeAndMultilineDataCanOmitTheHeader()
    {
        var lines = await ExportLinesAsync([Row("夏祭り.mp3", "祭 / 夏祭り.mp3", 4500000,
            "2024-07-01 10:00:00", "Expósito\nlínea 2", "祭")], new CsvListExportOptions { IncludeHeader = false });
        Assert.Equal("夏祭り.mp3,祭 / 夏祭り.mp3,file,4500000,2024-07-01T10:00:00.0000000+00:00,\"Expósito\nlínea 2\",祭", lines[0]);
    }

    [Fact]
    public async Task StreamingWritesRecordsAndHonorsCancellation()
    {
        var bytes = await ExportAsync(Enumerable.Range(0, 5000).Select(index => Row($"file-{index:0000}.txt", null, index)),
            new CsvListExportOptions { Columns = ["Name", "SizeBytes"], IncludeHeader = false });
        var lines = Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF').Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(5000, lines.Length);
        Assert.Equal("file-0000.txt,0", lines[0]);
        Assert.Equal("file-4999.txt,4999", lines[^1]);

        var cancelledPath = Path.Combine(workspace.FullName, "cancelled.csv");
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() => new CsvListExportPlugin(new RecordingTranslationService()).WriteAsync(
            cancelledPath, new InMemoryCatalogRepository(),
            cancellationToken: cancelled.Token));
        Assert.False(File.Exists(cancelledPath));
    }

}
