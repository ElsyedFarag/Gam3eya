using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Group.Dtos;
using Gam3eya.Domain.Enums;
using MediatR;

namespace Gam3eya.Application.Features.Group.Commands.PauseGroup
{
    public record PauseGroupCommand(Guid Id) : IRequest<GroupResponse>;

    public class PauseGroupCommandValidator : AbstractValidator<PauseGroupCommand>
    {
        public PauseGroupCommandValidator()
        {
            RuleFor(x => x.Id).NotEmpty().WithMessage("معرّف الجروب مطلوب.");
        }
    }

    public class PauseGroupCommandHandler : IRequestHandler<PauseGroupCommand, GroupResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public PauseGroupCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<GroupResponse> Handle(PauseGroupCommand request, CancellationToken cancellationToken)
        {
            var group = await _unitOfWork.Repository<Domain.Entities.Group>()
                .GetByIdAsync(request.Id, cancellationToken)
                ?? throw new NotFoundException("Group", request.Id);

            await GroupAuthorizationGuard.EnsureCanManageAsync(
                _unitOfWork, _currentUser, request.Id, cancellationToken);

            if (group.Status != Status.Active)
            {
                throw new ConflictException(
                    $"لا يمكن إيقاف الجمعية مؤقتًا وهي في حالة '{group.Status}'. يجب أن تكون Active.");
            }

            var oldStatus = group.Status;
            group.Status = Status.Paused;

            _unitOfWork.Repository<Domain.Entities.Group>().Update(group);

            await GroupAuditLogger.LogAsync(
                _unitOfWork,
                _currentUser,
                action: "GroupPaused",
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
