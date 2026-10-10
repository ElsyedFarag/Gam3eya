using System.Text.Json;
using Gam3eya.Application.Common.Interfaces;

namespace Gam3eya.Application.Features.CashPaymentRequests.Common
{
    /// <summary>
    /// Every step of the cash-payment-request lifecycle (request/confirm/
    /// reject/cancel) is a financial event and must leave an AuditLog row,
    /// per the project's business rules - mirrors PaymentAuditLogger.
    /// </summary>
    public static class CashPaymentRequestAuditLogger
    {
        public static async Task LogAsync(
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            string action,
            Guid cashPaymentRequestId,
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
                EntityName = nameof(Domain.Entities.CashPaymentRequest),
                EntityId = cashPaymentRequestId,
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
