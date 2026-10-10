using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Group.Dtos;
using Gam3eya.Domain.Enums;
using MediatR;

namespace Gam3eya.Application.Features.Group.Commands.ResumeGroup
{
    public record ResumeGroupCommand(Guid Id) : IRequest<GroupResponse>;

    public class ResumeGroupCommandValidator : AbstractValidator<ResumeGroupCommand>
    {
        public ResumeGroupCommandValidator()
        {
            RuleFor(x => x.Id).NotEmpty().WithMessage("معرّف الجروب مطلوب.");
        }
    }

    public class ResumeGroupCommandHandler : IRequestHandler<ResumeGroupCommand, GroupResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public ResumeGroupCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<GroupResponse> Handle(ResumeGroupCommand request, CancellationToken cancellationToken)
        {
            var group = await _unitOfWork.Repository<Domain.Entities.Group>()
                .GetByIdAsync(request.Id, cancellationToken)
                ?? throw new NotFoundException("Group", request.Id);

            await GroupAuthorizationGuard.EnsureCanManageAsync(
                _unitOfWork, _currentUser, request.Id, cancellationToken);

            if (group.Status != Status.Paused)
            {
                throw new ConflictException(
                    $"لا يمكن استئناف الجمعية وهي في حالة '{group.Status}'. يجب أن تكون Paused.");
            }

            var oldStatus = group.Status;
            group.Status = Status.Active;

            _unitOfWork.Repository<Domain.Entities.Group>().Update(group);

            await GroupAuditLogger.LogAsync(
                _unitOfWork,
                _currentUser,
                action: "GroupResumed",
                groupId: group.Id,
                oldValues: new { Status = oldStatus },
                newValues: new { Status = group.Status },
                cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            var activeMembersCount = await _unitOfWork.Repository<Domain.Entities.GroupMember>().CountAsync(
                m => m.GroupId == group.Id && m.Status == GroupMemberStatus.Active,
                cancellationToken);

            return group.ToResponse() with { MembersCount = activeMembersCount };
        }
    }
}
