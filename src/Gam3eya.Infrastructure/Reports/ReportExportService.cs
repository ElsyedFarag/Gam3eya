using ClosedXML.Excel;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Common.Models;
using Gam3eya.Domain.Common;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Gam3eya.Infrastructure.Reports;

/// <summary>
/// Renders the same <see cref="ReportExportDocument"/> to either PDF or
/// Excel. Kept free of EF/repository concerns exactly like
/// <see cref="Gam3eya.Infrastructure.Receipts.ReceiptPdfService"/> - every
/// Export*QueryHandler builds the document from data it already fetched
/// and authorized, this class only knows how to lay it out.
///
/// IMPORTANT - Arabic text in the PDF output depends on a font with
/// Arabic glyphs being available to the process (see ArabicFontFamily
/// below). ClosedXML/Excel has no such dependency - Excel shapes and
/// mirrors Arabic text itself regardless of how the .xlsx was written,
/// so the Excel export needs nothing extra. The PDF path could not be
/// visually verified in the environment this was written in (no
/// screen/renderer available), so before relying on it in production:
/// confirm the deployment server actually has an Arabic-capable font
/// installed under this name (e.g. `apt-get install fonts-noto-core` on
/// Debian/Ubuntu, which provides "Noto Sans Arabic"), and open a
/// generated PDF to confirm the Arabic glyphs join correctly rather than
/// rendering as boxes/disconnected letters.
/// </summary>
public class ReportExportService : IReportExportService
{
    private const string ArabicFontFamily = "Noto Sans Arabic";

    public byte[] GeneratePdf(ReportExportDocument document)
    {
        var pdfDocument = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(30);
                page.DefaultTextStyle(x => x.FontFamily(ArabicFontFamily).FontSize(10));
                // Mirrors the whole page layout (margins, alignment,
                // table column order) right-to-left - this is a layout
                // concern QuestPDF handles directly; it's separate from
                // whether the *font* can shape Arabic glyphs correctly.
                page.ContentFromRightToLeft();

                page.Header().Column(column =>
                {
                    column.Item().Text(document.Title).FontSize(18).Bold();
                    column.Item().Text(document.Subtitle).FontSize(11).FontColor(Colors.Grey.Darken1);
                });

                page.Content().PaddingVertical(15).Column(column =>
                {
                    column.Spacing(14);

                    if (document.Summary.Count > 0)
                    {
                        column.Item().Border(1).BorderColor(Colors.Grey.Lighten2).Padding(10).Column(summaryColumn =>
                        {
                            summaryColumn.Spacing(4);
                            foreach (var line in document.Summary)
                            {
                                summaryColumn.Item().Row(row =>
                                {
                                    row.RelativeItem().Text(line.Label).SemiBold();
                                    row.RelativeItem().AlignLeft().Text(line.Value);
                                });
                            }
                        });
                    }

                    foreach (var table in document.Tables)
                    {
                        column.Item().Column(tableColumn =>
                        {
                            if (!string.IsNullOrWhiteSpace(table.Title))
                            {
                                tableColumn.Item().PaddingBottom(4).Text(table.Title).Bold().FontSize(12);
                            }

                            tableColumn.Item().Table(t =>
                            {
                                t.ColumnsDefinition(columns =>
                                {
                                    for (var i = 0; i < table.Headers.Count; i++)
                                    {
                                        columns.RelativeColumn();
                                    }
                                });

                                t.Header(header =>
                                {
                                    for (var i = 0; i < table.Headers.Count; i++)
                                    {
                                        header.Cell()
                                            .Background(Colors.Grey.Lighten3)
                                            .Padding(4)
                                            .Text(table.Headers[i])
                                            .Bold();
                                    }
                                });

                                foreach (var row in table.Rows)
                                {
                                    for (var i = 0; i < row.Count; i++)
                                    {
                                        var cell = t.Cell().Padding(4).Text(row[i]);
                                        if (table.RightAlignColumns is { } align && i < align.Count && align[i])
                                        {
                                            cell.AlignRight();
                                        }
                                    }
                                }
                            });
                        });
                    }
                });

                page.Footer().Row(row =>
                {
                    row.RelativeItem().Text($"أُنشئ بواسطة: {document.GeneratedByName}").FontSize(8);
                    row.RelativeItem().AlignLeft().Text($"{CairoTime.ToCairoLocalTime(document.GeneratedAt):yyyy-MM-dd HH:mm}").FontSize(8);
                });
            });
        });

        return pdfDocument.GeneratePdf();
    }

    public byte[] GenerateExcel(ReportExportDocument document)
    {
        using var workbook = new XLWorkbook();

        // Right-to-left sheet view so column A renders on the right, the
        // way it would look in a normal Arabic spreadsheet - this is a
        // pure Excel display setting, unrelated to the PDF's font
        // concern; ClosedXML/Excel needs no special font for this.
        var summarySheet = workbook.Worksheets.Add(TrimSheetName(document.Title, "ملخص"));
        summarySheet.RightToLeft = true;

        var row = 1;
        summarySheet.Cell(row, 1).Value = document.Title;
        summarySheet.Cell(row, 1).Style.Font.Bold = true;
        summarySheet.Cell(row, 1).Style.Font.FontSize = 14;
        row++;

        summarySheet.Cell(row, 1).Value = document.Subtitle;
        summarySheet.Cell(row, 1).Style.Font.FontColor = XLColor.Gray;
        row += 2;

        foreach (var line in document.Summary)
        {
            summarySheet.Cell(row, 1).Value = line.Label;
            summarySheet.Cell(row, 1).Style.Font.Bold = true;
            summarySheet.Cell(row, 2).Value = line.Value;
            row++;
        }

        summarySheet.Cell(row + 1, 1).Value = $"أُنشئ بواسطة: {document.GeneratedByName} — {CairoTime.ToCairoLocalTime(document.GeneratedAt):yyyy-MM-dd HH:mm}";
        summarySheet.Cell(row + 1, 1).Style.Font.FontSize = 9;
        summarySheet.Cell(row + 1, 1).Style.Font.FontColor = XLColor.Gray;

        summarySheet.Columns(1, 2).AdjustToContents();

        var usedSheetNames = new HashSet<string> { summarySheet.Name };

        foreach (var table in document.Tables)
        {
            var sheetName = TrimSheetName(table.Title ?? "بيانات", "بيانات");
            sheetName = MakeUniqueSheetName(sheetName, usedSheetNames);

            var sheet = workbook.Worksheets.Add(sheetName);
            sheet.RightToLeft = true;

            for (var col = 0; col < table.Headers.Count; col++)
            {
                var headerCell = sheet.Cell(1, col + 1);
                headerCell.Value = table.Headers[col];
                headerCell.Style.Font.Bold = true;
                headerCell.Style.Fill.BackgroundColor = XLColor.FromHtml("#F1F5F3");
            }

            for (var r = 0; r < table.Rows.Count; r++)
            {
                var rowData = table.Rows[r];
                for (var col = 0; col < rowData.Count; col++)
                {
                    var cell = sheet.Cell(r + 2, col + 1);
                    // Numbers/amounts are written as actual Excel number
                    // values (not text) when the column is right-aligned
                    // and parses cleanly, so totals/sorting/formatting
                    // work natively in Excel instead of the column being
                    // stuck as text.
                    var isNumericColumn = table.RightAlignColumns is { } align
                        && col < align.Count
                        && align[col];

                    if (isNumericColumn
                        && decimal.TryParse(rowData[col], System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var numericValue))
                    {
                        cell.Value = numericValue;
                        cell.Style.NumberFormat.Format = "#,##0.00";
                    }
                    else
                    {
                        cell.Value = rowData[col];
                    }
                }
            }

            if (table.Headers.Count > 0)
            {
                sheet.Range(1, 1, Math.Max(1, table.Rows.Count + 1), table.Headers.Count).SetAutoFilter();
                sheet.Columns(1, table.Headers.Count).AdjustToContents();
            }

            usedSheetNames.Add(sheet.Name);
        }

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    // Excel sheet names: max 31 chars, and can't contain \ / ? * [ ] : -
    // silently stripped/truncated here rather than letting ClosedXML
    // throw, since a table Title comes from report data (e.g. a group
    // name) that wasn't written with spreadsheet constraints in mind.
    private static string TrimSheetName(string name, string fallback)
    {
        var cleaned = new string(name.Where(c => !"\\/?*[]:".Contains(c)).ToArray()).Trim();
        if (string.IsNullOrWhiteSpace(cleaned))
        {
            cleaned = fallback;
        }

        return cleaned.Length > 31 ? cleaned[..31] : cleaned;
    }

    private static string MakeUniqueSheetName(string name, HashSet<string> used)
    {
        if (used.Add(name))
        {
            return name;
        }

        for (var i = 2; ; i++)
        {
            var candidate = $"{name.Substring(0, Math.Min(name.Length, 28))} {i}";
            if (used.Add(candidate))
            {
                return candidate;
            }
        }
    }
}
