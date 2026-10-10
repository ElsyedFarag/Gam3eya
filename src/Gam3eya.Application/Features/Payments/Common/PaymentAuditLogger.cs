using System.Text.Json;
using Gam3eya.Application.Common.Interfaces;

namespace Gam3eya.Application.Features.Payments.Common
{
    /// <summary>
    /// Every Payment/Payout record or correction is a sensitive financial
    /// operation and must leave an AuditLog row, per the project's business
    /// rules. Mirrors <c>GroupAuditLogger</c>/<c>MemberAuditLogger</c> for
    /// the Payments feature.
    /// </summary>
    public static class PaymentAuditLogger
    {
        public static Task LogAsync(
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            string action,
            Guid paymentId,
            object? oldValues,
            object? newValues,
            CancellationToken cancellationToken)
            => LogAsync(
                unitOfWork,
                currentUser.UserId,
                currentUser.IpAddress,
                currentUser.UserAgent,
                action,
                paymentId,
                oldValues,
                newValues,
                cancellationToken);

        /// <summary>
        /// Overload for flows with no HTTP-authenticated
        /// <see cref="ICurrentUserService"/> to draw from - e.g. a payment
        /// gateway webhook, where the "actor" is whoever originally
        /// initiated the checkout, not whoever is calling this request.
        /// </summary>
        public static async Task LogAsync(
            IUnitOfWork unitOfWork,
            Guid? userId,
            string? ipAddress,
            string? userAgent,
            string action,
            Guid paymentId,
            object? oldValues,
            object? newValues,
            CancellationToken cancellationToken)
        {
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
                EntityName = nameof(Domain.Entities.Payment),
                EntityId = paymentId,
                OldValues = oldValues is null ? null : JsonSerializer.Serialize(oldValues),
                NewValues = newValues is null ? null : JsonSerializer.Serialize(newValues),
                IpAddress = ipAddress,
                UserAgent = userAgent,
            };

            await unitOfWork.Repository<Domain.Entities.AuditLog>()
                .AddAsync(entry, cancellationToken);
        }
    }
}
