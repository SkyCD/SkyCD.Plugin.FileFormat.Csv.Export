namespace SkyCD.Plugin.FileFormat.Csv.Export.Exceptions;

public sealed class CsvInvalidSeparatorException()
    : CsvListExportException("Separator must be a single character other than a quote or line break.");
