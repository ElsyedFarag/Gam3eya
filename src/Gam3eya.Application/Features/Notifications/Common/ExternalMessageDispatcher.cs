using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Notifications.Common
{
    /// <summary>
    /// Enqueues a WhatsApp (or, if that fails later, SMS) message for a
    /// user's important events - payment confirmations, installment
    /// reminders, etc. Mirrors <see cref="NotificationDispatcher"/>'s
    /// pattern (adds to the UnitOfWork, does NOT call SaveChangesAsync -
    /// the caller's own SaveChangesAsync persists it as part of the same
    /// atomic operation) but is a deliberately separate, explicit call at
    /// each call site rather than a parameter threaded through
    /// NotificationDispatcher.NotifyAsync - only a handful of notification
    /// types actually warrant leaving the app, so every call site opts in
    /// by name instead of every one of NotifyAsync's many existing callers
    /// needing to make that decision.
    ///
    /// Actual delivery happens later, out of band, via
    /// ExternalMessageDispatcherBackgroundService calling IMessagingService -
    /// this only ever does a DB insert, so a Twilio outage can never fail
    /// or slow down the business operation that triggered the message.
    /// </summary>
    public static class ExternalMessageDispatcher
    {
        public static async Task EnqueueAsync(
            IUnitOfWork unitOfWork,
            Guid userId,
            string message,
            CancellationToken cancellationToken)
        {
            var user = await unitOfWork.Repository<Domain.Entities.ApplicationUser>()
                .Query()
                .SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);

            if (user is null
                || !user.ExternalNotificationsEnabled
                || !user.PhoneNumberConfirmed
                || string.IsNullOrWhiteSpace(user.PhoneNumber))
            {
                // No *verified* phone on file (see RequestPhoneVerificationCommand /
                // VerifyPhoneNumberCommand - phone verification now exists),
                // or the user opted out - in-app notification (already
                // created by NotificationDispatcher alongside this call) is
                // all they get.
                return;
            }

            var externalMessage = new Domain.Entities.ExternalMessage
            {
                UserId = userId,
                Channel = ExternalMessageChannel.WhatsApp,
                Status = ExternalMessageStatus.Pending,
                PhoneNumber = user.PhoneNumber,
                Message = message,
            };

            await unitOfWork.Repository<Domain.Entities.ExternalMessage>()
                .AddAsync(externalMessage, cancellationToken);
        }
    }
}
