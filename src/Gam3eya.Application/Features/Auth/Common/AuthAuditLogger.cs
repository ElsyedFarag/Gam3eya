using System.Text.Json;
using Gam3eya.Application.Common.Interfaces;

namespace Gam3eya.Application.Features.Auth.Common
{
    /// <summary>
    /// Same pattern as PayoutAuditLogger/PaymentAuditLogger/etc for the
    /// Auth feature - starts with just Terms acceptance
    /// (AcceptTermsCommandHandler), since that's the first Auth event this
    /// project needs a durable, queryable consent record for (relevant if
    /// there's ever a dispute or a compliance request about when a
    /// specific user agreed to a specific Terms version).
    /// </summary>
    public static class AuthAuditLogger
    {
        public static async Task LogAsync(
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            string action,
            Guid userId,
            object? newValues,
            CancellationToken cancellationToken)
        {
            var entry = new Domain.Entities.AuditLog
            {
                UserId = userId,
                Action = action,
                EntityName = nameof(Domain.Entities.ApplicationUser),
                EntityId = userId,
                NewValues = newValues is null ? null : JsonSerializer.Serialize(newValues),
                IpAddress = currentUser.IpAddress,
                UserAgent = currentUser.UserAgent,
            };

            await unitOfWork.Repository<Domain.Entities.AuditLog>()
                .AddAsync(entry, cancellationToken);
        }
    }
}
