using FluentValidation;
using Gam3eya.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Notifications.Commands.SubscribeToPush
{
    public record SubscribeToPushCommand(string Endpoint, string P256dh, string Auth) : IRequest;

    public class SubscribeToPushCommandValidator : AbstractValidator<SubscribeToPushCommand>
    {
        public SubscribeToPushCommandValidator()
        {
            RuleFor(x => x.Endpoint).NotEmpty().MaximumLength(500);
            RuleFor(x => x.P256dh).NotEmpty().MaximumLength(200);
            RuleFor(x => x.Auth).NotEmpty().MaximumLength(100);
        }
    }

    /// <summary>
    /// Upserts by Endpoint (not by UserId+Endpoint) - a browser's push
    /// subscription is a single physical thing the browser hands back
    /// unchanged on every call to PushManager.subscribe() as long as the
    /// permission/subscription is still valid, so the same Endpoint
    /// showing up again always means "keep this one row current",
    /// whether that's a key rotation for the same user or (a shared
    /// computer, a different account logged in) reassigning it to
    /// whoever is asking now.
    /// </summary>
    public class SubscribeToPushCommandHandler : IRequestHandler<SubscribeToPushCommand>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public SubscribeToPushCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task Handle(SubscribeToPushCommand request, CancellationToken cancellationToken)
        {
            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var repo = _unitOfWork.Repository<Domain.Entities.PushSubscription>();

            var existing = await repo.Query()
                .SingleOrDefaultAsync(s => s.Endpoint == request.Endpoint, cancellationToken);

            if (existing is not null)
            {
                existing.UserId = userId;
                existing.P256dh = request.P256dh;
                existing.Auth = request.Auth;
                existing.UserAgent = _currentUser.UserAgent;
                repo.Update(existing);
            }
            else
            {
                await repo.AddAsync(
                    new Domain.Entities.PushSubscription
                    {
                        UserId = userId,
                        Endpoint = request.Endpoint,
                        P256dh = request.P256dh,
                        Auth = request.Auth,
                        UserAgent = _currentUser.UserAgent,
                    },
                    cancellationToken);
            }

            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }
    }
}
