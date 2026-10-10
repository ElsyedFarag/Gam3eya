namespace Gam3eya.Application.Common.Interfaces;

/// <summary>The "Group" sheet as raw text - parsing/validation happens in the Application layer so the rules live in one place.</summary>
public sealed record ImportedGroupRow(
    string? Name,
    string? Description,
    string? ContributionAmount,
    string? Frequency,
    string? StartDate,
    string? EndDate,
    string? Currency,
    string? OwnerEmail);

/// <param name="RowNumber">The 1-based spreadsheet row, so error messages point at the exact line.</param>
public sealed record ImportedMemberRow(int RowNumber, string? Email);

/// <param name="FileError">Set when the file itself is unusable (not .xlsx, corrupt, missing sheets, too big once unzipped...).</param>
public sealed record GroupImportSheet(
    ImportedGroupRow? Group,
    IReadOnlyList<ImportedMemberRow> Members,
    string? FileError);

public interface IGroupImportService
{
    /// <summary>Reads an uploaded .xlsx defensively. Never throws for bad input - reports it in <see cref="GroupImportSheet.FileError"/>.</summary>
    GroupImportSheet Read(byte[] file);

    /// <summary>A ready-to-fill template with an instructions sheet and one example row.</summary>
    byte[] BuildTemplate();
}
