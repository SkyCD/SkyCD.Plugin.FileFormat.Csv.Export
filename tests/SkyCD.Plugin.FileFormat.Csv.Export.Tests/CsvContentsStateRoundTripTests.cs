using SkyCD.Testing;
using SkyCD.SDK.Database.Catalog.Items;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

using SkyCD.SDK.FileFormats.DataLoss;
using Xunit;

namespace SkyCD.Plugin.FileFormat.Csv.Export.Tests;

public sealed class CsvContentsStateRoundTripTests
{
    [Fact]
    public async Task ExportAssessesOmittedScanStateAndKeepsExistingHeader()
    {
        var workspace = Directory.CreateTempSubdirectory("skycd-csv-scan-state-");
        try
        {
            CatalogItem[] records =
            [
                new("complete", "Complete disc", CatalogItemKind.Media),
                new("unscanned", "Unscanned disc", CatalogItemKind.Media) { ContentsState = CatalogItemContentsState.NotScanned },
                new("partial", "Partial disc", CatalogItemKind.Media) { ContentsState = CatalogItemContentsState.Incomplete }
            ];
            var destination = Path.Combine(workspace.FullName, "catalog.csv");
            var plugin = new CsvCatalogPlugin();
            var loss = await plugin.AssessDataLossAsync("catalog.csv", new InMemoryCatalogRepository(records));
            Assert.Equal(2, loss[FileFormatDataLossCategories.EntryContentsStates]);

            await plugin.WriteAsync(destination, new InMemoryCatalogRepository(records));

            var lines = await File.ReadAllLinesAsync(destination);
            Assert.Equal("NodeId,ParentId,Kind,Name,SizeBytes", lines[0]);
            Assert.Equal(4, lines.Length);
            Assert.Contains(lines, line => line.Contains("Unscanned disc", StringComparison.Ordinal));
            Assert.Contains(lines, line => line.Contains("Partial disc", StringComparison.Ordinal));
            Assert.DoesNotContain(lines, line => line.Contains("NotScanned", StringComparison.Ordinal));
            Assert.DoesNotContain(lines, line => line.Contains("Incomplete", StringComparison.Ordinal));
        }
        finally
        {
            workspace.Delete(recursive: true);
        }
    }
}
