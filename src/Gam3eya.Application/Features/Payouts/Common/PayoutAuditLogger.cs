using System.Text.Json;
using Gam3eya.Application.Common.Interfaces;

namespace Gam3eya.Application.Features.Payouts.Common
{
    /// <summary>
    /// Every Payout state transition (Pay/Cancel) is a sensitive financial
    /// operation and must leave an AuditLog row, per the project's business
    /// rules. Mirrors <c>PaymentAuditLogger</c> for the Payouts feature.
    /// </summary>
    public static class PayoutAuditLogger
    {
        public static async Task LogAsync(
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            string action,
            Guid payoutId,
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
                EntityName = nameof(Domain.Entities.Payout),
                EntityId = payoutId,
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
