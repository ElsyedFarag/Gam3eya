using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Notifications.Commands.SendPendingExternalMessages
{
    /// <summary>
    /// System-triggered sweep, not a user action - no validator/authorization
    /// guard, same shape as MarkOverdueInstallmentsCommand. Actually calls
    /// out to Twilio (via IMessagingService) for every still-Pending
    /// <see cref="Domain.Entities.ExternalMessage"/>, bounded to a batch so
    /// one large backlog can't make a single sweep run unboundedly long.
    ///
    /// Retries a failed WhatsApp send up to <see cref="MaxAttempts"/> times
    /// across sweeps before giving up; once exhausted, and only if the user
    /// opted into <see cref="Domain.Entities.ApplicationUser.SmsFallbackEnabled"/>,
    /// queues a one-time SMS fallback for the same message.
    /// </summary>
    public record SendPendingExternalMessagesCommand : IRequest<int>;

    public class SendPendingExternalMessagesCommandHandler
        : IRequestHandler<SendPendingExternalMessagesCommand, int>
    {
        private const int MaxAttempts = 3;
        private const int BatchSize = 50;

        private readonly IUnitOfWork _unitOfWork;
        private readonly IMessagingService _messagingService;

        public SendPendingExternalMessagesCommandHandler(
            IUnitOfWork unitOfWork,
            IMessagingService messagingService)
        {
            _unitOfWork = unitOfWork;
            _messagingService = messagingService;
        }

        public async Task<int> Handle(SendPendingExternalMessagesCommand request, CancellationToken cancellationToken)
        {
            var repo = _unitOfWork.Repository<Domain.Entities.ExternalMessage>();

            var pending = await repo.Query()
                .Where(m => m.Status == ExternalMessageStatus.Pending)
                .OrderBy(m => m.CreatedAt)
                .Take(BatchSize)
                .ToListAsync(cancellationToken);

            var sentCount = 0;

            foreach (var externalMessage in pending)
            {
                externalMessage.AttemptCount++;

                var result = externalMessage.Channel == ExternalMessageChannel.WhatsApp
                    ? await _messagingService.SendWhatsAppAsync(
                        externalMessage.PhoneNumber, externalMessage.Message, cancellationToken)
                    : await _messagingService.SendSmsAsync(
                        externalMessage.PhoneNumber, externalMessage.Message, cancellationToken);

                if (result.Success)
                {
                    externalMessage.Status = ExternalMessageStatus.Sent;
                    externalMessage.SentAt = DateTime.UtcNow;
                    externalMessage.LastError = null;
                    sentCount++;
                }
                else
                {
                    externalMessage.LastError = Truncate(result.ErrorMessage);

                    if (externalMessage.AttemptCount >= MaxAttempts)
                    {
                        externalMessage.Status = ExternalMessageStatus.Failed;

                        if (externalMessage.Channel == ExternalMessageChannel.WhatsApp && !externalMessage.IsFallback)
                        {
                            await EnqueueSmsFallbackIfEligibleAsync(externalMessage, cancellationToken);
                        }
                    }

                    // Otherwise stays Pending - retried on a later sweep.
                }

                repo.Update(externalMessage);
            }

            if (pending.Count > 0)
            {
                await _unitOfWork.SaveChangesAsync(cancellationToken);
            }

            return sentCount;
        }

        private async Task EnqueueSmsFallbackIfEligibleAsync(
            Domain.Entities.ExternalMessage failedMessage,
            CancellationToken cancellationToken)
        {
            var user = await _unitOfWork.Repository<Domain.Entities.ApplicationUser>()
                .GetByIdAsync(failedMessage.UserId, cancellationToken);

            if (user is null || !user.SmsFallbackEnabled)
            {
                return;
            }

            await _unitOfWork.Repository<Domain.Entities.ExternalMessage>().AddAsync(
                new Domain.Entities.ExternalMessage
                {
                    UserId = failedMessage.UserId,
                    Channel = ExternalMessageChannel.Sms,
                    Status = ExternalMessageStatus.Pending,
                    PhoneNumber = failedMessage.PhoneNumber,
                    Message = failedMessage.Message,
                    IsFallback = true,
                },
                cancellationToken);
        }

        private static string? Truncate(string? value)
            => value is { Length: > 500 } ? value[..500] : value;
    }
}
