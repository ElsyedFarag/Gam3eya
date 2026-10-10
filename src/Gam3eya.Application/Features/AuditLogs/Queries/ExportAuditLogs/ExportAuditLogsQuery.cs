using System.Text;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Contracts.Constants;
using Gam3eya.Application.Features.AuditLogs.Queries.GetAuditLogs;
using Gam3eya.Application.Features.Group.Common;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.AuditLogs.Queries.ExportAuditLogs;

/// <summary>
/// Same filters as the on-screen list, rendered as CSV (newest first).
/// Capped at <see cref="MaxRows"/>: an uncapped export of a table that only
/// ever grows is a memory/timeout hazard, and the result says when it was
/// truncated so nobody mistakes a partial export for the full history.
/// </summary>
public record ExportAuditLogsQuery(
    string? EntityName,
    Guid? EntityId,
    Guid? UserId,
    string? Action,
    DateTime? From,
    DateTime? To) : IRequest<AuditLogExportResult>;

public record AuditLogExportResult(byte[] Content, int RowCount, bool Truncated);

public class ExportAuditLogsQueryHandler : IRequestHandler<ExportAuditLogsQuery, AuditLogExportResult>
{
    public const int MaxRows = 10_000;

    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;

    public ExportAuditLogsQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
    {
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<AuditLogExportResult> Handle(
        ExportAuditLogsQuery request,
        CancellationToken cancellationToken)
    {
        if (!_currentUser.HasPermission(Permissions.AuditView))
        {
            throw new UnauthorizedAccessException("AuditLogs are restricted to administrators.");
        }

        var query = AuditLogFilters.Apply(
            _unitOfWork.Repository<Domain.Entities.AuditLog>().Query().AsNoTracking(),
            request.EntityName, request.EntityId, request.UserId,
            request.Action, request.From, request.To);

        // Fetch one extra row purely to learn whether more existed.
        var rows = await query
            .OrderByDescending(a => a.CreatedAt)
            .Take(MaxRows + 1)
            .Select(a => new
            {
                a.CreatedAt,
                UserName = a.ApplicationUser == null
                    ? null
                    : (a.ApplicationUser.FirstName + " " + a.ApplicationUser.LastName).Trim(),
                a.UserId,
                a.Action,
                a.EntityName,
                a.EntityId,
                a.IpAddress,
                a.UserAgent,
                a.OldValues,
                a.NewValues,
            })
            .ToListAsync(cancellationToken);

        var truncated = rows.Count > MaxRows;
        if (truncated)
        {
            rows.RemoveAt(rows.Count - 1);
        }

        var sb = new StringBuilder();
        sb.AppendLine("CreatedAtUtc,UserName,UserId,Action,EntityName,EntityId,IpAddress,UserAgent,OldValues,NewValues");

        foreach (var r in rows)
        {
            sb.AppendLine(string.Join(',',
                Cell(r.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss")),
                Cell(r.UserName),
                Cell(r.UserId.ToString()),
                Cell(r.Action),
                Cell(r.EntityName),
                Cell(r.EntityId.ToString()),
                Cell(r.IpAddress),
                Cell(r.UserAgent),
                Cell(r.OldValues),
                Cell(r.NewValues)));
        }

        // UTF-8 BOM so Excel opens the Arabic names correctly.
        var content = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true).GetPreamble()
            .Concat(Encoding.UTF8.GetBytes(sb.ToString()))
            .ToArray();

        return new AuditLogExportResult(content, rows.Count, truncated);
    }

    /// <summary>
    /// RFC 4180 quoting, plus CSV-injection defence: user-controlled text
    /// (names, User-Agent, JSON values) that starts with = + - @ would run as
    /// a formula when an admin opens the file in Excel, so it is prefixed
    /// with an apostrophe.
    /// </summary>
    private static string Cell(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var v = value;
        if (v[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
        {
            v = "'" + v;
        }

        return v.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0
            ? "\"" + v.Replace("\"", "\"\"") + "\""
            : v;
    }
}
