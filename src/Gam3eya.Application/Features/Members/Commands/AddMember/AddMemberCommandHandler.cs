using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Kyc.Common;
using Gam3eya.Application.Features.Members.Common;
using Gam3eya.Application.Features.Members.Dtos;
using Gam3eya.Application.Features.Subscriptions.Common;
using Gam3eya.Domain.Enums;
using MediatR;

namespace Gam3eya.Application.Features.Members.Commands.AddMember
{
    public record AddMemberCommand(
        Guid GroupId,
        Guid UserId,
        GroupMemberRole? Role,
        int? CollectionOrder,
        decimal? ContributionAmount) : IRequest<GroupMemberResponse>;

    public class AddMemberCommandValidator : AbstractValidator<AddMemberCommand>
    {
        public AddMemberCommandValidator()
        {
            RuleFor(x => x.GroupId).NotEmpty().WithMessage("معرّف الجروب مطلوب.");

            RuleFor(x => x.UserId).NotEmpty().WithMessage("معرّف المستخدم مطلوب.");

            RuleFor(x => x.CollectionOrder)
                .GreaterThan(0).WithMessage("ترتيب الاستلام يجب أن يكون أكبر من صفر.")
                .When(x => x.CollectionOrder.HasValue);

            RuleFor(x => x.ContributionAmount)
                .GreaterThan(0).WithMessage("قيمة المساهمة يجب أن تكون أكبر من صفر.")
                .When(x => x.ContributionAmount.HasValue);

            RuleFor(x => x.Role)
                .IsInEnum().WithMessage("قيمة الدور (Role) غير صحيحة.")
                .When(x => x.Role.HasValue);
        }
    }

    public class AddMemberCommandHandler : IRequestHandler<AddMemberCommand, GroupMemberResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public AddMemberCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<GroupMemberResponse> Handle(AddMemberCommand request, CancellationToken cancellationToken)
        {
            var group = await _unitOfWork.Repository<Domain.Entities.Group>()
                .GetByIdAsync(request.GroupId, cancellationToken)
                ?? throw new NotFoundException("Group", request.GroupId);

            await GroupAuthorizationGuard.EnsureCanManageAsync(
                _unitOfWork, _currentUser, request.GroupId, cancellationToken);

            if (group.Status is Status.Completed or Status.Cancelled)
            {
                throw new ConflictException(
                    $"لا يمكن إضافة أعضاء لجمعية في حالة '{group.Status}'.");
            }

            var hasStartedCycles = await MemberLookupGuard.HasStartedCyclesAsync(
                _unitOfWork, request.GroupId, cancellationToken);

            if (hasStartedCycles && !GroupAuthorizationGuard.IsSuperAdmin(_currentUser))
            {
                throw new ConflictException(
                    "لا يمكن إضافة عضو جديد بعد بدء دورات الجمعية إلا بصلاحية Super Admin.");
            }

            var userExists = await _unitOfWork.Repository<Domain.Entities.ApplicationUser>()
                .AnyAsync(u => u.Id == request.UserId, cancellationToken);

            if (!userExists)
            {
                throw new NotFoundException("User", request.UserId);
            }

            var existingMembership = await _unitOfWork.Repository<Domain.Entities.GroupMember>()
                .SingleOrDefaultAsync(
                    m => m.GroupId == request.GroupId && m.UserId == request.UserId,
                    cancellationToken);

            if (existingMembership is not null && existingMembership.Status != GroupMemberStatus.Withdrawn)
            {
                throw new ConflictException("هذا المستخدم عضو بالفعل في هذه الجمعية.");
            }

            // Re-joining via a previously-withdrawn row still counts as
            // "one more seat", so the limit is checked here regardless of
            // whether existingMembership is null or a withdrawn row.
            await SubscriptionLimitGuard.EnsureCanAddMemberAsync(_unitOfWork, request.GroupId, cancellationToken);

            // Checked against the *new member's* (request.UserId) status,
            // not the admin/Owner performing this action - it's whoever
            // is about to hold a seat in a large group whose identity
            // needs verifying, regardless of who added them.
            await KycGuard.EnsureVerifiedForLargeGroupAsync(
                _unitOfWork,
                request.UserId,
                request.ContributionAmount ?? group.ContributionAmount,
                cancellationToken);

            var existingOrders = (await _unitOfWork.Repository<Domain.Entities.GroupMember>().FindAsync(
                    m => m.GroupId == request.GroupId && m.Status != GroupMemberStatus.Withdrawn,
                    cancellationToken))
                .Select(m => m.CollectionOrder)
                .ToList();

            int collectionOrder;
            if (request.CollectionOrder.HasValue)
            {
                if (existingOrders.Contains(request.CollectionOrder.Value))
                {
                    throw new ConflictException(
                        $"ترتيب الاستلام {request.CollectionOrder.Value} مستخدم بالفعل في هذه الجمعية.");
                }

                collectionOrder = request.CollectionOrder.Value;
            }
            else
            {
                collectionOrder = existingOrders.Count == 0 ? 1 : existingOrders.Max() + 1;
            }

            var member = new Domain.Entities.GroupMember
            {
                GroupId = request.GroupId,
                UserId = request.UserId,
                Role = request.Role ?? GroupMemberRole.Member,
                Status = GroupMemberStatus.Active,
                JoinDate = DateTime.UtcNow,
                CollectionOrder = collectionOrder,
                ContributionAmount = request.ContributionAmount ?? group.ContributionAmount,
            };

            await _unitOfWork.Repository<Domain.Entities.GroupMember>()
                .AddAsync(member, cancellationToken);

            await MemberAuditLogger.LogAsync(
                _unitOfWork,
                _currentUser,
                action: "MemberAdded",
                memberId: member.Id,
                oldValues: null,
                newValues: new { member.GroupId, member.UserId, member.Role, member.CollectionOrder, member.ContributionAmount },
                cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            member.User = await _unitOfWork.Repository<Domain.Entities.ApplicationUser>()
                .GetByIdAsync(request.UserId, cancellationToken) ?? member.User;

            return member.ToResponse();
        }
    }
}