using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Members.Common;
using Gam3eya.Application.Features.Members.Dtos;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Members.Commands.UpdateMember
{
    public record UpdateMemberCommand(
        Guid GroupId,
        Guid MemberId,
        GroupMemberRole Role,
        int CollectionOrder,
        decimal ContributionAmount) : IRequest<GroupMemberResponse>;

    public class UpdateMemberCommandValidator : AbstractValidator<UpdateMemberCommand>
    {
        public UpdateMemberCommandValidator()
        {
            RuleFor(x => x.GroupId).NotEmpty().WithMessage("معرّف الجروب مطلوب.");
            RuleFor(x => x.MemberId).NotEmpty().WithMessage("معرّف العضو مطلوب.");

            RuleFor(x => x.CollectionOrder)
                .GreaterThan(0).WithMessage("ترتيب الاستلام يجب أن يكون أكبر من صفر.");

            RuleFor(x => x.ContributionAmount)
                .GreaterThan(0).WithMessage("قيمة المساهمة يجب أن تكون أكبر من صفر.");

            RuleFor(x => x.Role)
                .IsInEnum().WithMessage("قيمة الدور (Role) غير صحيحة.");
        }
    }

    public class UpdateMemberCommandHandler : IRequestHandler<UpdateMemberCommand, GroupMemberResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public UpdateMemberCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<GroupMemberResponse> Handle(UpdateMemberCommand request, CancellationToken cancellationToken)
        {
            await GroupAuthorizationGuard.EnsureCanManageAsync(
                _unitOfWork, _currentUser, request.GroupId, cancellationToken);

            var member = await MemberLookupGuard.GetScopedMemberAsync(
                _unitOfWork, request.GroupId, request.MemberId, cancellationToken);

            var hasStartedCycles = await MemberLookupGuard.HasStartedCyclesAsync(
                _unitOfWork, request.GroupId, cancellationToken);

            var changesCollectionOrder = member.CollectionOrder != request.CollectionOrder;

            if (hasStartedCycles && changesCollectionOrder && !GroupAuthorizationGuard.IsSuperAdmin(_currentUser))
            {
                throw new ConflictException(
                    "لا يمكن تغيير ترتيب الاستلام (CollectionOrder) بعد بدء دورات الجمعية إلا بصلاحية Super Admin.");
            }

            if (changesCollectionOrder)
            {
                var orderTaken = await _unitOfWork.Repository<Domain.Entities.GroupMember>().AnyAsync(
                    m => m.GroupId == request.GroupId
                         && m.Id != member.Id
                         && m.Status != GroupMemberStatus.Withdrawn
                         && m.CollectionOrder == request.CollectionOrder,
                    cancellationToken);

                if (orderTaken)
                {
                    throw new ConflictException(
                        $"ترتيب الاستلام {request.CollectionOrder} مستخدم بالفعل في هذه الجمعية.");
                }
            }

            if (member.Role == GroupMemberRole.Owner
                && request.Role != GroupMemberRole.Owner
                && await MemberLookupGuard.IsLastActiveOwnerAsync(_unitOfWork, member, cancellationToken))
            {
                throw new ConflictException(
                    "لا يمكن تغيير دور آخر Owner نشط في الجمعية. يجب تعيين Owner آخر أولاً.");
            }

            var oldValues = new { member.Role, member.CollectionOrder, member.ContributionAmount };

            member.Role = request.Role;
            member.CollectionOrder = request.CollectionOrder;
            member.ContributionAmount = request.ContributionAmount;

            _unitOfWork.Repository<Domain.Entities.GroupMember>().Update(member);

            await MemberAuditLogger.LogAsync(
                _unitOfWork,
                _currentUser,
                action: "MemberUpdated",
                memberId: member.Id,
                oldValues: oldValues,
                newValues: new { member.Role, member.CollectionOrder, member.ContributionAmount },
                cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            member.User ??= await _unitOfWork.Repository<Domain.Entities.ApplicationUser>()
                .Query()
                .AsNoTracking()
                .SingleAsync(u => u.Id == member.UserId, cancellationToken);

            return member.ToResponse();
        }
    }
}