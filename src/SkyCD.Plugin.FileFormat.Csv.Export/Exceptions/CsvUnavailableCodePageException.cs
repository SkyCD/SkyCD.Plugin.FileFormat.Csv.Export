using System.Collections.Generic;
using SkyCD.SDK.Localization;

namespace SkyCD.Plugin.FileFormat.Csv.Export.Exceptions;

public sealed class CsvUnavailableCodePageException(int codePage)
    : CsvListExportException($"Code page {codePage} is not available on this platform."), IExceptionTranslationArguments
{
    public IReadOnlyList<object> TranslationArguments { get; } = [codePage];
}
