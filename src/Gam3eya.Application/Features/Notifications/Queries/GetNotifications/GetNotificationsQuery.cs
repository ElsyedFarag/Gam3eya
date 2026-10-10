using FluentValidation;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Notifications.Dtos;
using Gam3eya.Contracts.Constants;
using Gam3eya.Contracts.Responses;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Notifications.Queries.GetNotifications
{
    public record GetNotificationsQuery(
        int PageNumber,
        int PageSize,
        bool? IsRead) : IRequest<PaginatedResponse<NotificationResponse>>;

    public class GetNotificationsQueryValidator : AbstractValidator<GetNotificationsQuery>
    {
        public GetNotificationsQueryValidator()
        {
            RuleFor(x => x.PageNumber)
                .GreaterThanOrEqualTo(1).WithMessage("رقم الصفحة يجب أن يكون 1 على الأقل.");

            RuleFor(x => x.PageSize)
                .GreaterThanOrEqualTo(1).WithMessage("حجم الصفحة يجب أن يكون 1 على الأقل.")
                .LessThanOrEqualTo(PaginationDefaults.MaxPageSize)
                .WithMessage($"حجم الصفحة يجب ألا يتجاوز {PaginationDefaults.MaxPageSize}.");
        }
    }

    /// <summary>Always scoped to the caller - nobody can list another user's notifications.</summary>
    public class GetNotificationsQueryHandler
        : IRequestHandler<GetNotificationsQuery, PaginatedResponse<NotificationResponse>>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetNotificationsQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<PaginatedResponse<NotificationResponse>> Handle(
            GetNotificationsQuery request,
            CancellationToken cancellationToken)
        {
            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var query = _unitOfWork.Repository<Domain.Entities.Notification>()
                .Query().AsNoTracking()
                .Where(n => n.UserId == userId);

            if (request.IsRead is not null)
            {
                query = query.Where(n => n.IsRead == request.IsRead.Value);
            }

            var totalCount = await query.CountAsync(cancellationToken);

            var pageSize = Math.Min(request.PageSize, PaginationDefaults.MaxPageSize);
            var pageNumber = Math.Max(request.PageNumber, 1);

            var items = await query
                .OrderByDescending(n => n.CreatedAt)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Select(n => new NotificationResponse(
                    n.Id,
                    n.Title,
                    n.Message,
                    n.Type.ToString(),
                    n.IsRead,
                    n.CreatedAt,
                    n.ReadAt))
                .ToListAsync(cancellationToken);

            return PaginatedResponse<NotificationResponse>.Create(items, pageNumber, pageSize, totalCount);
        }
    }
}
