using System.Text.Json;
using Gam3eya.Application.Common.Interfaces;

namespace Gam3eya.Application.Features.Group.Common
{
    /// <summary>
    /// Every sensitive change to a Group (status transitions, edits to
    /// financial fields) must leave an AuditLog row, per the project's
    /// business rules. This centralizes that so handlers don't repeat the
    /// serialization boilerplate.
    /// </summary>
    public static class GroupAuditLogger
    {
        public static async Task LogAsync(
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            string action,
            Guid groupId,
            object? oldValues,
            object? newValues,
            CancellationToken cancellationToken)
        {
            var userId = currentUser.UserId;
            if (userId is null)
            {
                // Should never happen for authenticated endpoints, but never
                // block the actual operation because audit logging failed.
                return;
            }

            var entry = new Domain.Entities.AuditLog
            {
                UserId = userId.Value,
                Action = action,
                EntityName = nameof(Domain.Entities.Group),
                EntityId = groupId,
                OldValues = oldValues is null ? null : JsonSerializer.Serialize(oldValues),
                NewValues = newValues is null ? null : JsonSerializer.Serialize(newValues),
                IpAddress = currentUser.IpAddress,
                UserAgent = currentUser.UserAgent,
            };

            await unitOfWork.Repository<Domain.Entities.AuditLog>()
                .AddAsync(entry, cancellationToken);
        }
    }
}
