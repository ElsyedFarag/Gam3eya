using System.Text.Json;
using Gam3eya.Application.Common.Interfaces;

namespace Gam3eya.Application.Features.Admin.Common;

/// <summary>
/// Audit trail for back-office decisions (approving a withdrawal, a KYC
/// verdict, suspending an account...). The logged <c>UserId</c> is the
/// ADMIN who acted - not the account affected, which is the entity. The row
/// is only added to the unit of work; the caller's own SaveChanges commits it
/// in the same transaction as the decision, so a decision can never exist
/// without its audit entry (or vice versa).
/// </summary>
public static class AdminAuditLogger
{
    public static async Task LogAsync(
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUser,
        string action,
        string entityName,
        Guid entityId,
        object? oldValues,
        object? newValues,
        CancellationToken cancellationToken)
    {
        var actorId = currentUser.UserId
            ?? throw new UnauthorizedAccessException("Authentication is required.");

        var entry = new Domain.Entities.AuditLog
        {
            UserId = actorId,
            Action = action,
            EntityName = entityName,
            EntityId = entityId,
            OldValues = oldValues is null ? null : JsonSerializer.Serialize(oldValues),
            NewValues = newValues is null ? null : JsonSerializer.Serialize(newValues),
            IpAddress = currentUser.IpAddress,
            UserAgent = currentUser.UserAgent,
        };

        await unitOfWork.Repository<Domain.Entities.AuditLog>().AddAsync(entry, cancellationToken);
    }
}
