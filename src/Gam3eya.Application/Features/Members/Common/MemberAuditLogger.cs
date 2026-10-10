using Gam3eya.Application.Common.Interfaces;
using System.Text.Json;

namespace Gam3eya.Application.Features.Members.Common
{
    /// <summary>
    /// Every sensitive change to a GroupMember (role/collection-order/status
    /// changes) must leave an AuditLog row, per the project's business
    /// rules. Mirrors <c>GroupAuditLogger</c> for the Members feature.
    /// </summary>
    public static class MemberAuditLogger
    {
        public static async Task LogAsync(
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            string action,
            Guid memberId,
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
                EntityName = nameof(Domain.Entities.GroupMember),
                EntityId = memberId,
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