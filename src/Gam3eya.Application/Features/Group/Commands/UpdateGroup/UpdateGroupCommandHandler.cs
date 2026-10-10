using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Group.Dtos;
using Gam3eya.Domain.Enums;
using MediatR;

namespace Gam3eya.Application.Features.Group.Commands.UpdateGroup
{
    public record UpdateGroupCommand(
        Guid Id,
        string Name,
        string? Description,
        decimal ContributionAmount,
        Frequency Frequency,
        DateTime StartDate,
        DateTime? EndDate,
        Currency Currency) : IRequest<GroupResponse>;

    public class UpdateGroupCommandValidator : AbstractValidator<UpdateGroupCommand>
    {
        public UpdateGroupCommandValidator()
        {
            RuleFor(x => x.Id)
                .NotEmpty().WithMessage("معرّف الجروب مطلوب.");

            RuleFor(x => x.Name)
                .NotEmpty().WithMessage("اسم الجروب مطلوب.")
                .MaximumLength(150).WithMessage("اسم الجروب يجب ألا يتجاوز 150 حرف.");

            RuleFor(x => x.Description)
                .MaximumLength(500).WithMessage("الوصف يجب ألا يتجاوز 500 حرف.")
                .When(x => x.Description is not null);

            RuleFor(x => x.ContributionAmount)
                .GreaterThan(0).WithMessage("قيمة المساهمة يجب أن تكون أكبر من صفر.");

            RuleFor(x => x.Frequency)
                .IsInEnum().WithMessage("قيمة التكرار (Frequency) غير صحيحة.");

            RuleFor(x => x.Currency)
                .IsInEnum().WithMessage("قيمة العملة (Currency) غير صحيحة.");

            RuleFor(x => x.StartDate)
                .NotEmpty().WithMessage("تاريخ البداية مطلوب.");

            RuleFor(x => x.EndDate)
                .GreaterThan(x => x.StartDate)
                .WithMessage("تاريخ النهاية يجب أن يكون بعد تاريخ البداية.")
                .When(x => x.EndDate.HasValue);
        }
    }

    public class UpdateGroupCommandHandler : IRequestHandler<UpdateGroupCommand, GroupResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public UpdateGroupCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<GroupResponse> Handle(UpdateGroupCommand request, CancellationToken cancellationToken)
        {
            var group = await _unitOfWork.Repository<Domain.Entities.Group>()
                .GetByIdAsync(request.Id, cancellationToken)
                ?? throw new NotFoundException("Group", request.Id);

            await GroupAuthorizationGuard.EnsureCanManageAsync(
                _unitOfWork, _currentUser, request.Id, cancellationToken);

            var hasStartedCycles = await _unitOfWork.Repository<Domain.Entities.GroupCycle>().AnyAsync(
                c => c.GroupId == request.Id
                     && (c.Status == GroupCycleStatus.Active || c.Status == GroupCycleStatus.Completed),
                cancellationToken);

            var changesFinancialFields =
                group.ContributionAmount != request.ContributionAmount
                || group.Frequency != request.Frequency
                || group.StartDate != request.StartDate
                || group.Currency != request.Currency;

            if (hasStartedCycles && changesFinancialFields && !GroupAuthorizationGuard.IsSuperAdmin(_currentUser))
            {
                throw new ConflictException(
                    "لا يمكن تعديل البيانات المالية للجمعية بعد بدء أول دورة إلا بصلاحية Super Admin.");
            }

            var oldValues = new
            {
                group.Name,
                group.Description,
                group.ContributionAmount,
                group.Frequency,
                group.StartDate,
                group.EndDate,
                group.Currency
            };

            group.Name = request.Name;
            group.Description = request.Description;
            group.ContributionAmount = request.ContributionAmount;
            group.Frequency = request.Frequency;
            group.StartDate = request.StartDate;
            group.EndDate = request.EndDate;
            group.Currency = request.Currency;

            _unitOfWork.Repository<Domain.Entities.Group>().Update(group);

            await GroupAuditLogger.LogAsync(
                _unitOfWork,
                _currentUser,
                action: "GroupUpdated",
                groupId: group.Id,
                oldValues: oldValues,
                newValues: request,
                cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            var activeMembersCount = await _unitOfWork.Repository<Domain.Entities.GroupMember>().CountAsync(
                m => m.GroupId == group.Id && m.Status == GroupMemberStatus.Active,
                cancellationToken);

            return group.ToResponse() with { MembersCount = activeMembersCount };
        }
    }
}
