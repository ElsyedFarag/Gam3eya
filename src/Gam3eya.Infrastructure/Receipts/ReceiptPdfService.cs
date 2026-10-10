using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Common.Models;
using Gam3eya.Domain.Common;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Gam3eya.Infrastructure.Receipts;

/// <summary>
/// Renders a one-page A5 payment receipt with QuestPDF, branded to match
/// the app's own palette (see frontend/src/index.css - Nile teal / gold /
/// sand) rather than a generic black-on-white layout. Kept entirely free
/// of EF/repository concerns - the handler builds
/// <see cref="PaymentReceiptData"/> from the domain data, this class only
/// knows how to lay it out as a PDF.
///
/// IMPORTANT - same caveat as Gam3eya.Infrastructure.Reports.ReportExportService:
/// Arabic text here depends on a font with Arabic glyphs being available
/// to the process (see ArabicFontFamily below). This could not be
/// visually verified in the environment this was written in - confirm the
/// deployment server has an Arabic-capable font installed under this name
/// (e.g. `apt-get install fonts-noto-core` on Debian/Ubuntu) and open a
/// generated receipt to check the glyphs join correctly before relying on
/// this in production.
/// </summary>
public class ReceiptPdfService : IReceiptPdfService
{
    private const string ArabicFontFamily = "Noto Sans Arabic";

    // Mirrors frontend/src/index.css's --color-nile-*/--color-gold-*/
    // --color-sand-*/--color-danger-* custom properties, so a printed
    // receipt reads as the same product as the web app instead of a
    // plain black-and-white document bolted on separately.
    private static readonly string NileHex = "#0E3B34";
    private static readonly string NileDarkerHex = "#08211D";
    private static readonly string GoldHex = "#B98A2E";
    private static readonly string GoldLightHex = "#F7EED9";
    private static readonly string SandHex = "#FAF8F3";
    private static readonly string SandLineHex = "#E9E2D0";
    private static readonly string DangerHex = "#C1443A";
    private static readonly string DangerLightHex = "#F8E5E3";
    private static readonly string InkHex = "#08211D";
    private static readonly string MutedInkHex = "#146356";

    private static readonly IReadOnlyDictionary<string, string> PaymentMethodLabels = new Dictionary<string, string>
    {
        ["Cash"] = "نقدًا",
        ["VodafoneCash"] = "فودافون كاش",
        ["CreditCard"] = "بطاقة ائتمان",
        ["Other"] = "أخرى",
    };

    public byte[] GenerateReceipt(PaymentReceiptData data)
    {
        var memberName = $"{data.MemberFirstName} {data.MemberLastName}".Trim();
        var methodLabel = PaymentMethodLabels.TryGetValue(data.PaymentMethod, out var label)
            ? label
            : data.PaymentMethod;

        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A5);
                page.Margin(0);
                page.DefaultTextStyle(x => x.FontFamily(ArabicFontFamily).FontSize(10).FontColor(InkHex));
                page.ContentFromRightToLeft();
                page.PageColor(SandHex); // renamed from Background() in QuestPDF 2022.3

                page.Content().Column(column =>
                {
                    // Header band: full-bleed dark teal, echoes the app's
                    // own <Sidebar>/<Topbar> chrome color so the document
                    // is instantly recognizable as coming from this
                    // product rather than a generic invoicing tool.
                    column.Item().Background(NileHex).Padding(20).Column(header =>
                    {
                        header.Item().Row(row =>
                        {
                            row.RelativeItem().Column(titleColumn =>
                            {
                                titleColumn.Item().Text("إيصال دفعة").FontColor(Colors.White).FontSize(20).Bold();
                                titleColumn.Item().PaddingTop(2).Text(data.GroupName).FontColor(GoldLightHex).FontSize(12);
                            });

                            // Small circular "ج" wordmark, matching
                            // public/favicon.svg's teal-square + gold-
                            // circle mark, redrawn here in vector shapes
                            // since QuestPDF can't reference an external
                            // SVG/image file mid-layout without shipping
                            // the asset bytes alongside the assembly.
                            row.ConstantItem(40).Height(40)
                                .Background(GoldHex)
                                .AlignCenter().AlignMiddle()
                                .Text("ج").FontColor(NileDarkerHex).FontSize(20).Bold();
                        });

                        if (data.IsReversed)
                        {
                            header.Item().PaddingTop(10)
                                .Background(DangerHex)
                                .PaddingVertical(4).PaddingHorizontal(10)
                                .Text("تم عكس هذه الدفعة").FontColor(Colors.White).FontSize(10).Bold();
                        }
                    });

                    column.Item().Padding(20).Column(body =>
                    {
                        body.Spacing(16);

                        // Info card: label/value rows in a bordered box,
                        // the same "quiet metadata panel" treatment the
                        // report exports use for their summary section -
                        // keeps the receipt's two documents (this one and
                        // exported reports) visually related.
                        body.Item()
                            .Background(Colors.White)
                            .Border(1).BorderColor(SandLineHex)
                            .Padding(12)
                            .Column(info =>
                            {
                                info.Spacing(6);
                                AddInfoRow(info, "رقم الإيصال", data.PaymentId.ToString());
                                AddInfoRow(info, "العضو", memberName);
                                AddInfoRow(info, "تاريخ الدفعة", CairoTime.ToCairoLocalTime(data.PaymentDate).ToString("yyyy-MM-dd HH:mm"));
                                AddInfoRow(info, "طريقة الدفع", methodLabel);

                                if (!string.IsNullOrWhiteSpace(data.ReferenceNumber))
                                {
                                    AddInfoRow(info, "رقم مرجعي", data.ReferenceNumber);
                                }
                            });

                        // Amount panel: the single number a receipt exists
                        // to communicate, so it gets its own high-contrast
                        // gold-tinted block instead of competing with the
                        // metadata rows above at the same visual weight.
                        body.Item()
                            .Background(GoldLightHex)
                            .Border(1).BorderColor(GoldHex)
                            .Padding(14)
                            .Row(row =>
                            {
                                row.RelativeItem().AlignMiddle().Text("المبلغ المدفوع").FontColor(MutedInkHex).FontSize(12).SemiBold();
                                row.RelativeItem().AlignRight().Text($"{data.Amount:N2} {data.Currency}")
                                    .FontColor(NileHex).FontSize(22).Bold();
                            });

                        if (data.Allocations.Count > 0)
                        {
                            body.Item().Column(allocationSection =>
                            {
                                allocationSection.Item().PaddingBottom(6)
                                    .Text("توزيع الدفعة على الدورات").FontSize(11).Bold().FontColor(NileHex);

                                allocationSection.Item()
                                    .Border(1).BorderColor(SandLineHex)
                                    .Table(table =>
                                    {
                                        table.ColumnsDefinition(columns =>
                                        {
                                            columns.RelativeColumn();
                                            columns.RelativeColumn();
                                        });

                                        table.Header(tableHeader =>
                                        {
                                            tableHeader.Cell()
                                                .Background(NileHex).Padding(6)
                                                .Text("الدورة").FontColor(Colors.White).Bold().FontSize(9);
                                            tableHeader.Cell()
                                                .Background(NileHex).Padding(6).AlignRight()
                                                .Text("المبلغ").FontColor(Colors.White).Bold().FontSize(9);
                                        });

                                        var rowIndex = 0;
                                        foreach (var allocation in data.Allocations)
                                        {
                                            // Faint zebra striping so a
                                            // multi-cycle allocation list
                                            // (a member catching up on
                                            // several months at once) stays
                                            // easy to scan row-by-row.
                                            var rowBackground = rowIndex % 2 == 0 ? "#FFFFFF" : SandHex;
                                            rowIndex++;

                                            table.Cell().Background(rowBackground).Padding(6)
                                                .Text($"#{allocation.CycleNumber}").FontSize(9);
                                            table.Cell().Background(rowBackground).Padding(6).AlignRight()
                                                .Text($"{allocation.AllocatedAmount:N2} {data.Currency}").FontSize(9);
                                        }
                                    });
                            });
                        }

                        if (!string.IsNullOrWhiteSpace(data.Notes))
                        {
                            body.Item()
                                .Background(Colors.White)
                                .Border(1).BorderColor(SandLineHex)
                                .Padding(10)
                                .Text($"ملاحظات: {data.Notes}").FontSize(9).Italic().FontColor(MutedInkHex);
                        }

                        if (data.IsReversed && data.ReversedAt is not null)
                        {
                            body.Item()
                                .Background(DangerLightHex)
                                .Padding(10)
                                .Text($"عُكست هذه الدفعة بتاريخ {CairoTime.ToCairoLocalTime(data.ReversedAt.Value):yyyy-MM-dd HH:mm}.")
                                .FontColor(DangerHex).FontSize(9).Bold();
                        }
                    });
                });

                page.Footer()
                    .Background(Colors.White)
                    .BorderTop(1).BorderColor(SandLineHex)
                    .Padding(12)
                    .Row(row =>
                    {
                        row.RelativeItem().Text($"سجّلها: {data.RecordedByName}").FontSize(8).FontColor(MutedInkHex);
                        row.RelativeItem().AlignLeft()
                            .Text($"أُنشئ بتاريخ: {CairoTime.ToCairoLocalTime(data.GeneratedAt):yyyy-MM-dd HH:mm}").FontSize(8).FontColor(MutedInkHex);
                    });
            });
        });

        return document.GeneratePdf();
    }

    private static void AddInfoRow(QuestPDF.Fluent.ColumnDescriptor column, string label, string value)
    {
        column.Item().Row(row =>
        {
            row.RelativeItem().Text(label).FontColor(MutedInkHex).SemiBold();
            row.RelativeItem().AlignRight().Text(value).FontColor(InkHex);
        });
    }
}
