using SkyCD.Testing;
using SkyCD.SDK.Database.Catalog.Items;
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using SkyCD.SDK.FileFormats.Reading;
using SkyCD.SDK.FileFormats.Writing;
using Xunit;

namespace SkyCD.Plugin.FileFormat.Csv.Export.Tests;

public sealed class CsvCatalogPluginTests : IDisposable
{
    private readonly DirectoryInfo workspace = Directory.CreateTempSubdirectory("skycd-catalog-csv-");

    public void Dispose() => workspace.Delete(recursive: true);

    [Fact]
    public void SupportedFormatExposesOnlyTheExporterRole()
    {
        var plugin = new CsvCatalogPlugin();
        Assert.IsAssignableFrom<IFileExporterCapability>(plugin);
        Assert.IsNotAssignableFrom<IFileReaderCapability>(plugin);
        Assert.Equal("skycd-csv", plugin.SupportedFormat.FormatId);
        Assert.Contains(".csv", plugin.SupportedFormat.Extensions);
        Assert.False(plugin.SupportedFormat.CanRead);
        Assert.True(plugin.SupportedFormat.CanWrite);
    }

    [Fact]
    public async Task WritesOrderedTypedRecordsWithCsvQuotingAndNoBom()
    {
        var path = Path.Combine(workspace.FullName, "catalog.csv");
        CatalogItem[] records =
        [
            new("folder", "A, B", CatalogItemKind.Folder),
            new("file", "quoted \"name\"\nnext line", CatalogItemKind.File) { ParentId = "folder", Size = 5000000000 }
        ];
        IFileExporterCapability plugin = new CsvCatalogPlugin();

        var bytesWritten = await plugin.WriteAsync(path, new InMemoryCatalogRepository(records));

        await using var target = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);
        Assert.Equal(target.Length, bytesWritten);
        using var buffer = new MemoryStream();
        await target.CopyToAsync(buffer);
        var text = Encoding.UTF8.GetString(buffer.ToArray());
        var newline = Environment.NewLine;
        Assert.Equal("NodeId,ParentId,Kind,Name,SizeBytes" + newline +
            "folder,,folder,\"A, B\",0" + newline +
            "file,folder,file,\"quoted \"\"name\"\"\nnext line\",5000000000" + newline, text);
    }

    [Fact]
    public async Task DoesNotReplaceAnExistingFile()
    {
        var path = Path.Combine(workspace.FullName, "catalog.csv");
        await File.WriteAllTextAsync(path, "existing");

        await Assert.ThrowsAsync<IOException>(() => new CsvCatalogPlugin().WriteAsync(path, new InMemoryCatalogRepository()));

        Assert.Equal("existing", await File.ReadAllTextAsync(path));
    }
}
