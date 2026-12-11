namespace SkyCD.Plugin.FileFormat.Csv.Export.Exceptions;

public sealed class CsvUnsupportedEncodingException(string? name)
    : CsvListExportException($"Unsupported CSV encoding '{name}'.");
