using Gam3eya.Application.Features.Admin.Common;
using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Admin.Dtos;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Subscriptions.Queries.GetPlans;
using Gam3eya.Domain.Entities;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;

namespace Gam3eya.Application.Features.Admin.Commands.UpdatePlan
{
    public record UpdatePlanCommand(Guid PlanId, AdminUpdatePlanRequest Request) : IRequest<AdminPlanListItem>;

    public class UpdatePlanCommandValidator : AbstractValidator<UpdatePlanCommand>
    {
        public UpdatePlanCommandValidator()
        {
            RuleFor(x => x.PlanId).NotEmpty();
            RuleFor(x => x.Request.Name).NotEmpty().MaximumLength(100);
            RuleFor(x => x.Request.Description).MaximumLength(500);
            RuleFor(x => x.Request.MonthlyPrice).GreaterThanOrEqualTo(0);
            RuleFor(x => x.Request.YearlyPrice).GreaterThanOrEqualTo(0);
            RuleFor(x => x.Request.MaxActiveGroups).GreaterThanOrEqualTo(1)
                .When(x => x.Request.MaxActiveGroups is not null);
            RuleFor(x => x.Request.MaxMembersPerGroup).GreaterThanOrEqualTo(1)
                .When(x => x.Request.MaxMembersPerGroup is not null);
            RuleFor(x => x.Request.SortOrder).GreaterThanOrEqualTo(0);
        }
    }

    /// <summary>
    /// Changing an existing plan's price/limits never touches users
    /// already subscribed to it mid-period - Subscription rows only carry
    /// a PlanId, so the new terms apply from each subscriber's next
    /// renewal onward, same "existing customers keep what they signed up
    /// for until renewal" behavior most subscription platforms use.
    /// </summary>
    public class UpdatePlanCommandHandler : IRequestHandler<UpdatePlanCommand, AdminPlanListItem>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IDistributedCache _cache;

        public UpdatePlanCommandHandler(
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            IDistributedCache cache)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _cache = cache;
        }

        public async Task<AdminPlanListItem> Handle(UpdatePlanCommand command, CancellationToken cancellationToken)
        {
            if (!GroupAuthorizationGuard.IsSuperAdmin(_currentUser))
            {
                throw new UnauthorizedAccessException("تعديل الباقات مقصور على المشرف العام (SuperAdmin).");
            }

            var plan = await _unitOfWork.Repository<Plan>().GetByIdAsync(command.PlanId, cancellationToken)
                ?? throw new NotFoundException("Plan", command.PlanId);

            var request = command.Request;

            if (plan.IsDefault && !request.IsActive)
            {
                // The default plan is assigned automatically to every new
                // and lapsed user (SubscriptionLimitGuard.GetOrCreateAsync)
                // regardless of IsActive - deactivating it wouldn't stop
                // that, it would only hide the free tier from the public
                // pricing page, which is never the intent.
                throw new ConflictException("لا يمكن تعطيل الباقة الافتراضية (المجانية) - هي المستخدمة تلقائيًا لكل حساب جديد.");
            }

            var before = CreatePlan.CreatePlanCommandHandler.PlanSnapshot(plan);

            plan.Name = request.Name.Trim();
            plan.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
            plan.MonthlyPrice = request.MonthlyPrice;
            plan.YearlyPrice = request.YearlyPrice;
            plan.Currency = request.Currency;
            plan.MaxActiveGroups = request.MaxActiveGroups;
            plan.MaxMembersPerGroup = request.MaxMembersPerGroup;
            plan.AllowOnlinePayments = request.AllowOnlinePayments;
            plan.AllowExternalNotifications = request.AllowExternalNotifications;
            plan.IsActive = request.IsActive;
            plan.SortOrder = request.SortOrder;

            _unitOfWork.Repository<Plan>().Update(plan);

            await AdminAuditLogger.LogAsync(
                _unitOfWork, _currentUser,
                action: "PlanUpdated",
                entityName: nameof(Plan),
                entityId: plan.Id,
                oldValues: before,
                newValues: CreatePlan.CreatePlanCommandHandler.PlanSnapshot(plan),
                cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            // Same reasoning as CreatePlanCommandHandler - the public
            // pricing list just changed underneath whatever's cached.
            await _cache.RemoveAsync(GetPlansQuery.CacheKeyValue, cancellationToken);

            var activeSubscribersCount = await _unitOfWork.Repository<Domain.Entities.Subscription>()
                .Query()
                .CountAsync(s => s.PlanId == plan.Id && s.Status == SubscriptionStatus.Active, cancellationToken);

            return new AdminPlanListItem(
                plan.Id,
                plan.Code,
                plan.Name,
                plan.Description,
                plan.MonthlyPrice,
                plan.YearlyPrice,
                plan.Currency.ToString(),
                plan.MaxActiveGroups,
                plan.MaxMembersPerGroup,
                plan.AllowOnlinePayments,
                plan.AllowExternalNotifications,
                plan.IsDefault,
                plan.IsActive,
                plan.SortOrder,
                activeSubscribersCount);
        }
    }
}
