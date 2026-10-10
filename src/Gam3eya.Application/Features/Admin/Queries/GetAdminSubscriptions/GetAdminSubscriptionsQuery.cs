using FluentValidation;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Admin.Dtos;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Contracts.Constants;
using Gam3eya.Contracts.Responses;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Admin.Queries.GetAdminSubscriptions
{
    public record GetAdminSubscriptionsQuery(
        int PageNumber,
        int PageSize,
        string? Search,
        Guid? PlanId,
        SubscriptionStatus? Status) : IRequest<PaginatedResponse<AdminSubscriptionListItem>>;

    public class GetAdminSubscriptionsQueryValidator : AbstractValidator<GetAdminSubscriptionsQuery>
    {
        public GetAdminSubscriptionsQueryValidator()
        {
            RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
            RuleFor(x => x.PageSize).GreaterThanOrEqualTo(1).LessThanOrEqualTo(PaginationDefaults.MaxPageSize);
        }
    }

    /// <summary>
    /// Every subscription platform-wide - one row per user, per
    /// <see cref="Domain.Entities.Subscription"/>'s own doc comment - with
    /// the owning user's identity and plan name flattened in so the admin
    /// table doesn't need a second round-trip per row.
    /// </summary>
    public class GetAdminSubscriptionsQueryHandler
        : IRequestHandler<GetAdminSubscriptionsQuery, PaginatedResponse<AdminSubscriptionListItem>>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetAdminSubscriptionsQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<PaginatedResponse<AdminSubscriptionListItem>> Handle(
            GetAdminSubscriptionsQuery request,
            CancellationToken cancellationToken)
        {
            if (!_currentUser.HasPermission(Permissions.SubscriptionsView))
            {
                throw new UnauthorizedAccessException("The admin subscriptions list is restricted to administrators.");
            }

            var query = _unitOfWork.Repository<Domain.Entities.Subscription>().Query().AsNoTracking();

            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                var term = request.Search.Trim().ToLowerInvariant();
                query = query.Where(s =>
                    s.User.FirstName.ToLower().Contains(term) ||
                    s.User.LastName.ToLower().Contains(term) ||
                    (s.User.Email != null && s.User.Email.ToLower().Contains(term)));
            }

            if (request.PlanId is not null)
            {
                query = query.Where(s => s.PlanId == request.PlanId.Value);
            }

            if (request.Status is not null)
            {
                query = query.Where(s => s.Status == request.Status.Value);
            }

            var totalCount = await query.CountAsync(cancellationToken);

            var pageSize = Math.Min(request.PageSize, PaginationDefaults.MaxPageSize);
            var pageNumber = Math.Max(request.PageNumber, 1);

            var pageItems = await query
                .OrderByDescending(s => s.CreatedAt)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Select(s => new AdminSubscriptionListItem(
                    s.Id,
                    s.UserId,
                    s.User.FirstName + " " + s.User.LastName,
                    s.User.Email ?? string.Empty,
                    s.PlanId,
                    s.Plan.Name,
                    s.Plan.Code,
                    s.Status.ToString(),
                    s.BillingCycle.ToString(),
                    s.CurrentPeriodStart,
                    s.CurrentPeriodEnd,
                    s.CanceledAt,
                    s.CreatedAt))
                .ToListAsync(cancellationToken);

            return PaginatedResponse<AdminSubscriptionListItem>.Create(pageItems, pageNumber, pageSize, totalCount);
        }
    }
}
