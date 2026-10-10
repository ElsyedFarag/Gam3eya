using Gam3eya.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Notifications.Commands.MarkAllNotificationsRead
{
    public record MarkAllNotificationsReadCommand : IRequest<int>;

    /// <summary>
    /// Bulk-marks every unread notification belonging to the caller as
    /// read. Uses ExecuteUpdateAsync (a direct SQL UPDATE) instead of the
    /// usual load-mutate-SaveChangesAsync flow used elsewhere in this
    /// codebase: this is a read-state toggle, not a financial transaction,
    /// so there's nothing to audit-log and no reason to pull every
    /// notification into memory just to flip one flag on each of them.
    /// Returns the number of notifications updated.
    /// </summary>
    public class MarkAllNotificationsReadCommandHandler
        : IRequestHandler<MarkAllNotificationsReadCommand, int>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public MarkAllNotificationsReadCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<int> Handle(MarkAllNotificationsReadCommand request, CancellationToken cancellationToken)
        {
            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var utcNow = DateTime.UtcNow;

            var updatedCount = await _unitOfWork.Repository<Domain.Entities.Notification>()
                .Query()
                .Where(n => n.UserId == userId && !n.IsRead)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(n => n.IsRead, true)
                        .SetProperty(n => n.ReadAt, utcNow),
                    cancellationToken);

            return updatedCount;
        }
    }
}
