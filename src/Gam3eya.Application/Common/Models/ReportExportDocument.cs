namespace Gam3eya.Application.Common.Models
{
    /// <summary>File format requested for a report export.</summary>
    public enum ReportExportFileFormat
    {
        Pdf,
        Excel,
    }

    /// <summary>
    /// A labelled key/value pair rendered as a summary line at the top of
    /// an exported report (e.g. "إجمالي المحصّل" / "12,500.00 EGP").
    /// </summary>
    public record ReportExportSummaryLine(string Label, string Value);

    /// <summary>
    /// One table within an exported report. Every cell is a plain string
    /// - formatting (currency, dates, percentages) happens once in each
    /// report's own mapping code, so the renderer itself never needs to
    /// know about <c>decimal</c>/<c>DateTime</c>/enum types. Kept this
    /// generic on purpose: seven different report shapes (Financial,
    /// Summary, Members, Installments, Overdue, Payouts, single-Member)
    /// all reduce to "some summary numbers plus zero or more tables",
    /// so one renderer serves all of them instead of seven bespoke
    /// QuestPDF/ClosedXML layouts that would have to be kept in sync by
    /// hand.
    /// </summary>
    public record ReportExportTable(
        string? Title,
        IReadOnlyList<string> Headers,
        IReadOnlyList<IReadOnlyList<string>> Rows,
        /// <summary>
        /// True for columns that hold numbers/amounts, so the PDF/Excel
        /// renderer right-aligns them (financial figures read wrong
        /// left-aligned) instead of every caller repeating that choice.
        /// Same length as Headers, or null to left-align everything.
        /// </summary>
        IReadOnlyList<bool>? RightAlignColumns = null);

    /// <summary>
    /// Everything needed to render one report to either PDF or Excel.
    /// Each report's Export query handler builds one of these from its
    /// already-computed *ReportResponse (see ReportsDtos.cs) and hands it
    /// to <see cref="Interfaces.IReportExportService"/> - the query
    /// handler still owns all the business/authorization logic exactly as
    /// it did before this feature existed; export only adds a mapping +
    /// rendering step on top.
    /// </summary>
    public record ReportExportDocument(
        string Title,
        string Subtitle,
        IReadOnlyList<ReportExportSummaryLine> Summary,
        IReadOnlyList<ReportExportTable> Tables,
        string GeneratedByName,
        DateTime GeneratedAt);
}
