using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Group.Dtos;
using Gam3eya.Domain.Enums;
using MediatR;

namespace Gam3eya.Application.Features.Group.Commands.CancelGroup
{
    public record CancelGroupCommand(Guid Id) : IRequest<GroupResponse>;

    public class CancelGroupCommandValidator : AbstractValidator<CancelGroupCommand>
    {
        public CancelGroupCommandValidator()
        {
            RuleFor(x => x.Id).NotEmpty().WithMessage("معرّف الجروب مطلوب.");
        }
    }

    public class CancelGroupCommandHandler : IRequestHandler<CancelGroupCommand, GroupResponse>
    {
        private static readonly Status[] NotCancellableFrom = [Status.Completed, Status.Cancelled];

        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public CancelGroupCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<GroupResponse> Handle(CancelGroupCommand request, CancellationToken cancellationToken)
        {
            var group = await _unitOfWork.Repository<Domain.Entities.Group>()
                .GetByIdAsync(request.Id, cancellationToken)
                ?? throw new NotFoundException("Group", request.Id);

            await GroupAuthorizationGuard.EnsureCanManageAsync(
                _unitOfWork, _currentUser, request.Id, cancellationToken);

            if (NotCancellableFrom.Contains(group.Status))
            {
                throw new ConflictException(
                    $"لا يمكن إلغاء الجمعية وهي في حالة '{group.Status}'.");
            }

            var oldStatus = group.Status;
            group.Status = Status.Cancelled;

            _unitOfWork.Repository<Domain.Entities.Group>().Update(group);

            await GroupAuditLogger.LogAsync(
                _unitOfWork,
                _currentUser,
                action: "GroupCancelled",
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
