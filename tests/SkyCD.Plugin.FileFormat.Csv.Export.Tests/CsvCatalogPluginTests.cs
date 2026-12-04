using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using SkyCD.Plugin.FileFormat.Csv.Export;
using SkyCD.SDK.Capabilities.FileFormats;
using Xunit;

namespace SkyCD.Plugin.FileFormat.Csv.Export.Tests;

public class CsvCatalogPluginTests
{
    [Fact]
    public void SupportedFormat_ExposesCsvExportMetadata()
    {
        var format = new CsvCatalogPlugin().SupportedFormat;

        Assert.Equal("skycd-csv", format.FormatId);
        Assert.Contains(".csv", format.Extensions);
        Assert.False(format.CanRead);
        Assert.True(format.CanWrite);
    }

    [Fact]
    public async Task ReadAsync_RejectsInput()
    {
        var result = await new CsvCatalogPlugin().ReadAsync(new FileFormatReadRequest
        {
            FormatId = "skycd-csv",
            Source = Stream.Null
        });

        Assert.False(result.Success);
        Assert.Null(result.Payload);
    }

    [Fact]
    public async Task WriteAsync_AcceptsJsonArrayPayload()
    {
        var payload = JsonSerializer.Deserialize<JsonElement>(
            """
            [
              { "nodeId":"10", "parentId":"", "kind":"folder", "name":"Docs", "sizeBytes":"0" },
              { "nodeId":"11", "parentId":"10", "kind":"file", "name":"readme.txt", "sizeBytes":"15" }
            ]
            """);

        await using var target = new MemoryStream();
        var result = await new CsvCatalogPlugin().WriteAsync(new FileFormatWriteRequest
        {
            FormatId = "skycd-csv",
            Target = target,
            Payload = payload
        });

        Assert.True(result.Success, result.Error);
        var text = Encoding.UTF8.GetString(target.ToArray());
        Assert.Contains("10,,folder,Docs,0", text);
        Assert.Contains("11,10,file,readme.txt,15", text);
    }

    [Fact]
    public async Task WriteAsync_AcceptsCatalogPayloadObjectWithNodes()
    {
        var payload = JsonSerializer.Deserialize<JsonElement>(
            """
            {
              "nodes": [
                { "NodeId":"1", "Kind":"folder", "Name":"Žąsis", "SizeBytes":0 },
                { "NodeId":"2", "ParentId":"1", "Kind":"file", "Name":"日本語", "SizeBytes":9007199254740993 }
              ],
              "customFields": [{ "id":"qa", "name":"QA", "type":"text" }],
              "virtualCollections": [{ "id":"qa-set", "name":"QA Set", "nodeIds":["2"] }]
            }
            """);

        await using var target = new MemoryStream();
        var result = await new CsvCatalogPlugin().WriteAsync(new FileFormatWriteRequest
        {
            FormatId = "skycd-csv",
            Target = target,
            Payload = payload
        });

        Assert.True(result.Success, result.Error);
        var text = Encoding.UTF8.GetString(target.ToArray());
        Assert.Contains("1,,folder,Žąsis,0", text, System.StringComparison.Ordinal);
        Assert.Contains("2,1,file,日本語,9007199254740993", text, System.StringComparison.Ordinal);
        Assert.DoesNotContain("customFields", text, System.StringComparison.Ordinal);
        Assert.DoesNotContain("virtualCollections", text, System.StringComparison.Ordinal);
    }

    [Fact]
    public async Task WriteAsync_QuotesMultilineNames()
    {
        await using var target = new MemoryStream();
        var write = await new CsvCatalogPlugin().WriteAsync(new FileFormatWriteRequest
        {
            FormatId = "skycd-csv",
            Target = target,
            Payload = new List<Dictionary<string, object?>>
            {
                new() { ["NodeId"] = "file", ["Name"] = "Track, \"Live\"\nMix" }
            }
        });
        Assert.True(write.Success, write.Error);
        Assert.Contains("\"Track, \"\"Live\"\"\nMix\"", Encoding.UTF8.GetString(target.ToArray()));
    }
}
