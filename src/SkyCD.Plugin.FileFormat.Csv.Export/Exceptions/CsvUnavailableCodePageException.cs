namespace SkyCD.Plugin.FileFormat.Csv.Export.Exceptions;

public sealed class CsvUnavailableCodePageException(int codePage)
    : CsvListExportException($"Code page {codePage} is not available on this platform.");
