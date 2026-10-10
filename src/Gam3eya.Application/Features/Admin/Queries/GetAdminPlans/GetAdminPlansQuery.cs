using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Contracts.Constants;
using Gam3eya.Application.Features.Admin.Dtos;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Admin.Queries.GetAdminPlans
{
    public record GetAdminPlansQuery : IRequest<IReadOnlyList<AdminPlanListItem>>;

    /// <summary>
    /// Every plan regardless of <see cref="Domain.Entities.Plan.IsActive"/>
    /// - unlike the public GetPlansQuery (active/purchasable only, used by
    /// the pricing page), the admin screen needs to see and re-enable
    /// retired plans too.
    /// </summary>
    public class GetAdminPlansQueryHandler : IRequestHandler<GetAdminPlansQuery, IReadOnlyList<AdminPlanListItem>>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetAdminPlansQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<IReadOnlyList<AdminPlanListItem>> Handle(
            GetAdminPlansQuery request,
            CancellationToken cancellationToken)
        {
            if (!_currentUser.HasPermission(Permissions.PlansView))
            {
                throw new UnauthorizedAccessException("Managing plans is restricted to administrators.");
            }

            var plans = await _unitOfWork.Repository<Domain.Entities.Plan>()
                .Query().AsNoTracking()
                .OrderBy(p => p.SortOrder)
                .Select(p => new
                {
                    p.Id,
                    p.Code,
                    p.Name,
                    p.Description,
                    p.MonthlyPrice,
                    p.YearlyPrice,
                    p.Currency,
                    p.MaxActiveGroups,
                    p.MaxMembersPerGroup,
                    p.AllowOnlinePayments,
                    p.AllowExternalNotifications,
                    p.IsDefault,
                    p.IsActive,
                    p.SortOrder,
                    ActiveSubscribersCount = p.Subscriptions.Count(s => s.Status == SubscriptionStatus.Active),
                })
                .ToListAsync(cancellationToken);

            return plans
                .Select(p => new AdminPlanListItem(
                    p.Id,
                    p.Code,
                    p.Name,
                    p.Description,
                    p.MonthlyPrice,
                    p.YearlyPrice,
                    p.Currency.ToString(),
                    p.MaxActiveGroups,
                    p.MaxMembersPerGroup,
                    p.AllowOnlinePayments,
                    p.AllowExternalNotifications,
                    p.IsDefault,
                    p.IsActive,
                    p.SortOrder,
                    p.ActiveSubscribersCount))
                .ToList();
        }
    }
}
