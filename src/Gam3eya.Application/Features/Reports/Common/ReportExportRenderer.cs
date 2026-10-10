using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Common.Models;

namespace Gam3eya.Application.Features.Reports.Common
{
    public record ReportExportFile(byte[] Content, string FileName, string ContentType);

    /// <summary>
    /// Turns a <see cref="ReportExportDocument"/> into bytes for the
    /// requested format - centralizes the format→(renderer method,
    /// extension, content-type) mapping so each of the seven
    /// Export*QueryHandlers doesn't repeat its own switch statement.
    /// </summary>
    public static class ReportExportRenderer
    {
        public static ReportExportFile Render(
            IReportExportService exportService,
            ReportExportDocument document,
            ReportExportFileFormat format,
            string baseFileName)
        {
            return format switch
            {
                ReportExportFileFormat.Pdf => new ReportExportFile(
                    exportService.GeneratePdf(document),
                    $"{baseFileName}.pdf",
                    "application/pdf"),
                ReportExportFileFormat.Excel => new ReportExportFile(
                    exportService.GenerateExcel(document),
                    $"{baseFileName}.xlsx",
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"),
                _ => throw new ArgumentOutOfRangeException(nameof(format), format, "Unknown export format."),
            };
        }
    }
}
