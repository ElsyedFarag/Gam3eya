using FluentValidation;
using Gam3eya.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Notifications.Commands.UnsubscribeFromPush
{
    /// <summary>
    /// Deleted by Endpoint alone, not scoped to the current user -
    /// pushManager.getSubscription()/unsubscribe() on the frontend only
    /// ever hands back this browser's own endpoint, so there's no risk
    /// of one user removing another's subscription by guessing an
    /// endpoint URL; scoping to the caller's UserId as well would only
    /// break the legitimate case of unsubscribing after already logging
    /// out (see NotificationsController.UnsubscribeFromPush).
    /// </summary>
    public record UnsubscribeFromPushCommand(string Endpoint) : IRequest;

    public class UnsubscribeFromPushCommandValidator : AbstractValidator<UnsubscribeFromPushCommand>
    {
        public UnsubscribeFromPushCommandValidator()
        {
            RuleFor(x => x.Endpoint).NotEmpty().MaximumLength(500);
        }
    }

    public class UnsubscribeFromPushCommandHandler : IRequestHandler<UnsubscribeFromPushCommand>
    {
        private readonly IUnitOfWork _unitOfWork;

        public UnsubscribeFromPushCommandHandler(IUnitOfWork unitOfWork)
        {
            _unitOfWork = unitOfWork;
        }

        public async Task Handle(UnsubscribeFromPushCommand request, CancellationToken cancellationToken)
        {
            var repo = _unitOfWork.Repository<Domain.Entities.PushSubscription>();

            var existing = await repo.Query()
                .SingleOrDefaultAsync(s => s.Endpoint == request.Endpoint, cancellationToken);

            if (existing is null)
            {
                // Already gone (double-unsubscribe, or it expired and was
                // cleaned up by the dispatcher) - not an error.
                return;
            }

            repo.Remove(existing);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }
    }
}
