using System.Globalization;
using System.IO.Compression;
using ClosedXML.Excel;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Admin.Import;

namespace Gam3eya.Infrastructure.Imports;

/// <summary>
/// Reads/produces the bulk-import workbook. Uploaded files are untrusted, and
/// an .xlsx is a ZIP: a tiny file can expand to gigabytes ("zip bomb") and
/// exhaust the server's memory. So the archive is inspected BEFORE any spreadsheet
/// library touches it, formulas are never evaluated, and nothing here throws for
/// bad input - problems come back as <see cref="GroupImportSheet.FileError"/>.
/// </summary>
public sealed class GroupImportService : IGroupImportService
{
    private const long MaxUncompressedBytes = 20L * 1024 * 1024;
    private const int MaxZipEntries = 100;
    private const int MaxRows = GroupImportLimits.MaxInvitees + 100;

    private static readonly string[] GroupColumns =
        { "Name", "Description", "ContributionAmount", "Frequency", "StartDate", "EndDate", "Currency", "OwnerEmail" };

    public GroupImportSheet Read(byte[] file)
    {
        if (file is null || file.Length == 0) return Bad("لم يتم رفع ملف.");
        if (file.Length > GroupImportLimits.MaxFileBytes) return Bad("حجم الملف أكبر من 1 ميجا.");

        // "PK" - every .xlsx is a ZIP. Rejects renamed .xls/.csv/.exe early.
        if (file.Length < 4 || file[0] != 0x50 || file[1] != 0x4B)
        {
            return Bad("الملف ليس بصيغة Excel الحديثة (.xlsx).");
        }

        try
        {
            using (var zip = new ZipArchive(new MemoryStream(file), ZipArchiveMode.Read))
            {
                if (zip.Entries.Count > MaxZipEntries) return Bad("الملف غير صالح (محتويات كثيرة جدًا).");
                if (zip.Entries.Sum(e => e.Length) > MaxUncompressedBytes) return Bad("الملف غير صالح (حجمه بعد فك الضغط كبير جدًا).");
            }

            using var workbook = new XLWorkbook(new MemoryStream(file));

            var groupSheet = Find(workbook, "Group");
            var memberSheet = Find(workbook, "Members");
            if (groupSheet is null || memberSheet is null)
            {
                return Bad("الملف لازم يحتوي ورقتين بالاسم Group و Members - حمّل القالب واستخدمه.");
            }

            return new GroupImportSheet(ReadGroup(groupSheet), ReadMembers(memberSheet, out var tooMany), tooMany ? "عدد الصفوف في ورقة Members كبير جدًا." : null);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or NotSupportedException or ArgumentException or InvalidOperationException)
        {
            return Bad("الملف تالف أو ليس ملف Excel (.xlsx) صالح.");
        }
    }

    private static GroupImportSheet Bad(string message) =>
        new(null, Array.Empty<ImportedMemberRow>(), message);

    private static IXLWorksheet? Find(XLWorkbook workbook, string name) =>
        workbook.Worksheets.FirstOrDefault(w => string.Equals(w.Name, name, StringComparison.OrdinalIgnoreCase));

    private static ImportedGroupRow ReadGroup(IXLWorksheet sheet)
    {
        // Row 1 = headers (any order, any case), row 2 = values.
        var columns = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var cell in sheet.Row(1).CellsUsed())
        {
            columns.TryAdd(cell.GetString().Trim(), cell.Address.ColumnNumber);
        }

        string? Get(string header) =>
            columns.TryGetValue(header, out var col) ? Text(sheet.Cell(2, col)) : null;

        return new ImportedGroupRow(
            Get("Name"), Get("Description"), Get("ContributionAmount"), Get("Frequency"),
            Get("StartDate"), Get("EndDate"), Get("Currency"), Get("OwnerEmail"));
    }

    private static List<ImportedMemberRow> ReadMembers(IXLWorksheet sheet, out bool tooMany)
    {
        tooMany = false;
        var emailColumn = sheet.Row(1).CellsUsed()
            .FirstOrDefault(c => string.Equals(c.GetString().Trim(), "Email", StringComparison.OrdinalIgnoreCase))
            ?.Address.ColumnNumber ?? 1;

        var last = sheet.LastRowUsed()?.RowNumber() ?? 1;
        if (last - 1 > MaxRows)
        {
            tooMany = true;
            return new List<ImportedMemberRow>();
        }

        var rows = new List<ImportedMemberRow>();
        for (var r = 2; r <= last; r++)
        {
            rows.Add(new ImportedMemberRow(r, Text(sheet.Cell(r, emailColumn))));
        }

        return rows;
    }

    /// <summary>Plain text of a cell. Formulas are NOT evaluated (null), dates become yyyy-MM-dd, numbers use the invariant culture.</summary>
    private static string? Text(IXLCell cell)
    {
        if (cell.IsEmpty() || cell.HasFormula) return null;

        var value = cell.DataType switch
        {
            XLDataType.DateTime => cell.GetDateTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            XLDataType.Number => cell.GetDouble().ToString(CultureInfo.InvariantCulture),
            _ => cell.GetString(),
        };

        value = value.Trim();
        return value.Length == 0 ? null : value;
    }

    public byte[] BuildTemplate()
    {
        using var workbook = new XLWorkbook();

        var help = workbook.Worksheets.Add("تعليمات");
        help.RightToLeft = true;
        var lines = new[]
        {
            "قالب استيراد جمعية بأعضائها دفعة واحدة",
            "",
            "1) ورقة Group: صف واحد فيه بيانات الجمعية (الصف 2). لا تغيّر أسماء الأعمدة.",
            "   • Frequency: Weekly أو BiWeekly أو Monthly",
            "   • Currency: EGP أو USD أو EUR أو GBP",
            "   • StartDate / EndDate: بصيغة yyyy-MM-dd (مثال 2026-12-01). EndDate اختياري",
            "   • OwnerEmail: إيميل حساب موجود بالفعل - هو مالك الجمعية",
            "2) ورقة Members: عمود Email - إيميل عضو في كل صف (الصف 2 فما بعد).",
            "   • الأعضاء لازم يكون عندهم حسابات. كل واحد بيوصله دعوة ويوافق عليها بنفسه.",
            $"   • الحد الأقصى {GroupImportLimits.MaxInvitees} عضو. المالك بيتضاف تلقائيًا فلا تكتبه.",
            "3) ارفع الملف من صفحة الاستيراد، راجع المعاينة، ثم أكّد الإنشاء.",
            "• الجمعية بتتعمل بحالة مسودة (Draft) ولا تبدأ إلا بعد تفعيلها.",
        };
        for (var i = 0; i < lines.Length; i++) help.Cell(i + 1, 1).Value = lines[i];
        help.Cell(1, 1).Style.Font.Bold = true;
        help.Column(1).Width = 90;

        var group = workbook.Worksheets.Add("Group");
        for (var i = 0; i < GroupColumns.Length; i++)
        {
            var header = group.Cell(1, i + 1);
            header.Value = GroupColumns[i];
            header.Style.Font.Bold = true;
            header.Style.Fill.BackgroundColor = XLColor.LightGray;
        }

        var example = new[] { "جمعية الأصدقاء", "جمعية شهرية", "1000", "Monthly", "2026-12-01", "", "EGP", "owner@example.com" };
        for (var i = 0; i < example.Length; i++)
        {
            // Everything as text: stops Excel turning 2026-12-01 into a locale-dependent date.
            group.Cell(2, i + 1).Style.NumberFormat.Format = "@";
            group.Cell(2, i + 1).Value = example[i];
        }

        group.Columns().AdjustToContents();

        var members = workbook.Worksheets.Add("Members");
        members.Cell(1, 1).Value = "Email";
        members.Cell(1, 1).Style.Font.Bold = true;
        members.Cell(1, 1).Style.Fill.BackgroundColor = XLColor.LightGray;
        members.Cell(2, 1).Value = "member1@example.com";
        members.Cell(3, 1).Value = "member2@example.com";
        members.Column(1).Width = 40;

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }
}
