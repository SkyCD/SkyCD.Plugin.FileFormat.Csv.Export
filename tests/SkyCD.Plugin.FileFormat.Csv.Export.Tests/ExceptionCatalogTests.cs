using SkyCD.Plugin.FileFormat.Csv.Export.Exceptions;
using SkyCD.SDK.Localization;
using Xunit;

namespace SkyCD.Plugin.FileFormat.Csv.Export.Tests;

public sealed class ExceptionCatalogTests
{
    [Theory]
    [InlineData("en", "Choose a single separator", "The selected code page", "The selected encoding")]
    [InlineData("lt", "Pasirinkite vieną skirtuko", "Pasirinktas kodų puslapis", "Pasirinkta koduotė")]
    public void ListExporterRegistersTranslations(string culture, string separator, string codePage, string encoding)
    {
        var registry = new RecordingRegistry();
        _ = new CsvListExportPlugin(registry);

        var catalog = Assert.IsType<EmbeddedTranslationCatalog>(registry.Catalog);
        var yaml = Assert.IsType<string>(catalog.GetCatalog(culture));
        Assert.Contains($"{LeafKey(typeof(CsvInvalidSeparatorException))}: \"{separator}", yaml);
        Assert.Contains($"{LeafKey(typeof(CsvUnavailableCodePageException))}: \"{codePage}", yaml);
        Assert.Contains($"{LeafKey(typeof(CsvUnsupportedEncodingException))}: \"{encoding}", yaml);
    }

    private static string LeafKey(System.Type exceptionType)
    {
        var key = ExceptionTranslationKey.FromType(exceptionType);
        return key[(key.LastIndexOf('.') + 1)..];
    }

    private sealed class RecordingRegistry : ITranslationRegistry
    {
        public EmbeddedTranslationCatalog? Catalog { get; private set; }

        public void RegisterCatalog(EmbeddedTranslationCatalog catalog) => Catalog = catalog;
    }
}
