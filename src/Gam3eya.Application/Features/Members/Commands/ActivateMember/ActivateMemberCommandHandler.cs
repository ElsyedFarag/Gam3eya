using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Members.Common;
using Gam3eya.Application.Features.Members.Dtos;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Members.Commands.ActivateMember
{
    public record ActivateMemberCommand(Guid GroupId, Guid MemberId) : IRequest<GroupMemberResponse>;

    public class ActivateMemberCommandValidator : AbstractValidator<ActivateMemberCommand>
    {
        public ActivateMemberCommandValidator()
        {
            RuleFor(x => x.GroupId).NotEmpty().WithMessage("معرّف الجروب مطلوب.");
            RuleFor(x => x.MemberId).NotEmpty().WithMessage("معرّف العضو مطلوب.");
        }
    }

    public class ActivateMemberCommandHandler : IRequestHandler<ActivateMemberCommand, GroupMemberResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public ActivateMemberCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<GroupMemberResponse> Handle(ActivateMemberCommand request, CancellationToken cancellationToken)
        {
            await GroupAuthorizationGuard.EnsureCanManageAsync(
                _unitOfWork, _currentUser, request.GroupId, cancellationToken);

            var member = await MemberLookupGuard.GetScopedMemberAsync(
                _unitOfWork, request.GroupId, request.MemberId, cancellationToken);

            if (member.Status != GroupMemberStatus.Suspended)
            {
                throw new ConflictException(
                    $"لا يمكن تفعيل العضو وهو في حالة '{member.Status}'. يجب أن يكون Suspended.");
            }

            var orderTaken = await _unitOfWork.Repository<Domain.Entities.GroupMember>().AnyAsync(
                m => m.GroupId == request.GroupId
                     && m.Id != member.Id
                     && m.Status != GroupMemberStatus.Withdrawn
                     && m.CollectionOrder == member.CollectionOrder,
                cancellationToken);

            if (orderTaken)
            {
                throw new ConflictException(
                    $"لا يمكن إعادة تفعيل العضو لأن ترتيب الاستلام {member.CollectionOrder} أصبح مستخدمًا لعضو آخر.");
            }

            var oldStatus = member.Status;
            member.Status = GroupMemberStatus.Active;

            _unitOfWork.Repository<Domain.Entities.GroupMember>().Update(member);

            await MemberAuditLogger.LogAsync(
                _unitOfWork,
                _currentUser,
                action: "MemberActivated",
                memberId: member.Id,
                oldValues: new { Status = oldStatus },
                newValues: new { Status = member.Status },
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