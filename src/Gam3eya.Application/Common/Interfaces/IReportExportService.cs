using Gam3eya.Application.Common.Models;

namespace Gam3eya.Application.Common.Interfaces
{
    /// <summary>
    /// Renders a <see cref="ReportExportDocument"/> to a downloadable
    /// file. Lives in Infrastructure (implemented with QuestPDF/ClosedXML)
    /// for the same reason as <see cref="IReceiptPdfService"/>: rendering
    /// is presentation work, not a Controller's job, and the Application
    /// layer shouldn't need to reference either PDF or spreadsheet
    /// libraries directly.
    /// </summary>
    public interface IReportExportService
    {
        byte[] GeneratePdf(ReportExportDocument document);

        byte[] GenerateExcel(ReportExportDocument document);
    }
}
