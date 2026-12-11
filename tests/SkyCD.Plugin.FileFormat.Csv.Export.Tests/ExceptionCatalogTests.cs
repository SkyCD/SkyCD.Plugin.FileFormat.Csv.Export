using SkyCD.Plugin.FileFormat.Csv.Export.Exceptions;
using SkyCD.SDK.Localization;
using Xunit;

namespace SkyCD.Plugin.FileFormat.Csv.Export.Tests;

public sealed class ExceptionCatalogTests
{
    [Theory]
    [InlineData("en", "Choose a single separator", "The selected code page {0}", "The selected encoding")]
    [InlineData("lt", "Pasirinkite vieną skirtuko", "Pasirinktas kodų puslapis {0}", "Pasirinkta koduotė")]
    public void ListExporterRegistersTranslations(string culture, string separator, string codePage, string encoding)
    {
        Assert.Single(typeof(CsvListExportPlugin).GetConstructors());
        var registry = new RecordingTranslationRegistry();
        _ = new CsvListExportPlugin(registry);

        var catalog = Assert.IsType<EmbeddedTranslationCatalog>(registry.Catalog);
        var yaml = Assert.IsType<string>(catalog.GetCatalog(culture));
        Assert.Contains($"{LeafKey(typeof(CsvInvalidSeparatorException))}: \"{separator}", yaml);
        Assert.Contains($"{LeafKey(typeof(CsvUnavailableCodePageException))}: \"{codePage}", yaml);
        Assert.Contains($"{LeafKey(typeof(CsvUnsupportedEncodingException))}: \"{encoding}", yaml);
    }

    [Fact]
    public void OnlyTheNumericCodePageIsExposedAsAFormattingArgument()
    {
        var unavailable = new CsvUnavailableCodePageException(1252);
        Assert.Equal(1252, Assert.IsType<int>(Assert.Single(ExceptionTranslationKey.GetArguments(unavailable))));
        Assert.Empty(ExceptionTranslationKey.GetArguments(new CsvUnsupportedEncodingException("raw setting text")));
        Assert.Empty(ExceptionTranslationKey.GetArguments(new CsvInvalidSeparatorException()));
    }

    private static string LeafKey(System.Type exceptionType)
    {
        var key = ExceptionTranslationKey.FromType(exceptionType);
        return key[(key.LastIndexOf('.') + 1)..];
    }
}
