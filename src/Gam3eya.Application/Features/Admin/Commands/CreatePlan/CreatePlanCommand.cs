using Gam3eya.Application.Features.Admin.Common;
using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Admin.Dtos;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Subscriptions.Queries.GetPlans;
using Gam3eya.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;

namespace Gam3eya.Application.Features.Admin.Commands.CreatePlan
{
    public record CreatePlanCommand(AdminCreatePlanRequest Request) : IRequest<AdminPlanListItem>;

    public class CreatePlanCommandValidator : AbstractValidator<CreatePlanCommand>
    {
        public CreatePlanCommandValidator()
        {
            RuleFor(x => x.Request.Code)
                .NotEmpty()
                .MaximumLength(50)
                .Matches("^[a-z0-9-]+$")
                .WithMessage("الكود لازم يكون حروف إنجليزية صغيرة وأرقام وشرطات فقط (مثال: pro-plus).");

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
    /// New plans are never created as the default plan - see
    /// <see cref="AdminUpdatePlanRequest"/>'s doc comment for why
    /// reassigning IsDefault isn't exposed through this admin surface at
    /// all yet.
    /// </summary>
    public class CreatePlanCommandHandler : IRequestHandler<CreatePlanCommand, AdminPlanListItem>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IDistributedCache _cache;

        public CreatePlanCommandHandler(
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            IDistributedCache cache)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _cache = cache;
        }

        internal static object PlanSnapshot(Plan p) => new
        {
            p.Code,
            p.Name,
            p.MonthlyPrice,
            p.YearlyPrice,
            p.Currency,
            p.MaxActiveGroups,
            p.MaxMembersPerGroup,
            p.AllowOnlinePayments,
            p.AllowExternalNotifications,
            p.IsActive,
            p.SortOrder,
        };

        public async Task<AdminPlanListItem> Handle(CreatePlanCommand command, CancellationToken cancellationToken)
        {
            if (!GroupAuthorizationGuard.IsSuperAdmin(_currentUser))
            {
                throw new UnauthorizedAccessException("إنشاء باقات جديدة مقصور على المشرف العام (SuperAdmin).");
            }

            var request = command.Request;
            var normalizedCode = request.Code.Trim().ToLowerInvariant();

            var codeExists = await _unitOfWork.Repository<Plan>()
                .Query()
                .AnyAsync(p => p.Code == normalizedCode, cancellationToken);

            if (codeExists)
            {
                throw new ConflictException($"يوجد بالفعل باقة بنفس الكود \"{normalizedCode}\".");
            }

            var plan = new Plan
            {
                Code = normalizedCode,
                Name = request.Name.Trim(),
                Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
                MonthlyPrice = request.MonthlyPrice,
                YearlyPrice = request.YearlyPrice,
                Currency = request.Currency,
                MaxActiveGroups = request.MaxActiveGroups,
                MaxMembersPerGroup = request.MaxMembersPerGroup,
                AllowOnlinePayments = request.AllowOnlinePayments,
                AllowExternalNotifications = request.AllowExternalNotifications,
                IsDefault = false,
                IsActive = request.IsActive,
                SortOrder = request.SortOrder,
            };

            await _unitOfWork.Repository<Plan>().AddAsync(plan, cancellationToken);

            await AdminAuditLogger.LogAsync(
                _unitOfWork, _currentUser,
                action: "PlanCreated",
                entityName: nameof(Plan),
                entityId: plan.Id,
                oldValues: null,
                newValues: PlanSnapshot(plan),
                cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            // A new plan changes the public pricing list's contents, so
            // the cached copy GetPlansQuery may be serving is now stale -
            // drop it rather than wait out CacheDuration, so the new plan
            // (if created active) shows up immediately instead of up to
            // 10 minutes later.
            await _cache.RemoveAsync(GetPlansQuery.CacheKeyValue, cancellationToken);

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
                ActiveSubscribersCount: 0);
        }
    }
}
