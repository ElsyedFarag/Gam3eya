using Gam3eya.Domain.Entities;

namespace Gam3eya.Application.Features.AuditLogs.Queries.GetAuditLogs;

/// <summary>
/// The single definition of "which audit rows match these filters", shared
/// by the paged list and the CSV export so the file an admin downloads is
/// guaranteed to contain exactly the rows they were looking at on screen.
/// </summary>
internal static class AuditLogFilters
{
    public static IQueryable<AuditLog> Apply(
        IQueryable<AuditLog> query,
        string? entityName,
        Guid? entityId,
        Guid? userId,
        string? action,
        DateTime? from,
        DateTime? to)
    {
        if (!string.IsNullOrWhiteSpace(entityName))
        {
            query = query.Where(a => a.EntityName == entityName);
        }

        if (entityId is not null)
        {
            query = query.Where(a => a.EntityId == entityId.Value);
        }

        if (userId is not null)
        {
            query = query.Where(a => a.UserId == userId.Value);
        }

        if (!string.IsNullOrWhiteSpace(action))
        {
            query = query.Where(a => a.Action == action);
        }

        if (from is not null)
        {
            query = query.Where(a => a.CreatedAt >= from.Value);
        }

        if (to is not null)
        {
            query = query.Where(a => a.CreatedAt <= to.Value);
        }

        return query;
    }
}
