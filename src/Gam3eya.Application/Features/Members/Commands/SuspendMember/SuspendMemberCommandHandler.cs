using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Members.Common;
using Gam3eya.Application.Features.Members.Dtos;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Members.Commands.SuspendMember  
{
    public record SuspendMemberCommand(Guid GroupId, Guid MemberId) : IRequest<GroupMemberResponse>;

    public class SuspendMemberCommandValidator : AbstractValidator<SuspendMemberCommand>
    {
        public SuspendMemberCommandValidator()
        {
            RuleFor(x => x.GroupId).NotEmpty().WithMessage("معرّف الجروب مطلوب.");
            RuleFor(x => x.MemberId).NotEmpty().WithMessage("معرّف العضو مطلوب.");
        }
    }

    public class SuspendMemberCommandHandler : IRequestHandler<SuspendMemberCommand, GroupMemberResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public SuspendMemberCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<GroupMemberResponse> Handle(SuspendMemberCommand request, CancellationToken cancellationToken)
        {
            await GroupAuthorizationGuard.EnsureCanManageAsync(
                _unitOfWork, _currentUser, request.GroupId, cancellationToken);

            var member = await MemberLookupGuard.GetScopedMemberAsync(
                _unitOfWork, request.GroupId, request.MemberId, cancellationToken);

            if (member.Status != GroupMemberStatus.Active)
            {
                throw new ConflictException(
                    $"لا يمكن إيقاف العضو وهو في حالة '{member.Status}'. يجب أن يكون Active.");
            }

            if (await MemberLookupGuard.IsLastActiveOwnerAsync(_unitOfWork, member, cancellationToken))
            {
                throw new ConflictException(
                    "لا يمكن إيقاف آخر Owner نشط في الجمعية. يجب تعيين Owner آخر أولاً.");
            }

            var oldStatus = member.Status;
            member.Status = GroupMemberStatus.Suspended;

            _unitOfWork.Repository<Domain.Entities.GroupMember>().Update(member);

            await MemberAuditLogger.LogAsync(
                _unitOfWork,
                _currentUser,
                action: "MemberSuspended",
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