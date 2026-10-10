using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Group.Dtos;
using Gam3eya.Domain.Enums;
using MediatR;

namespace Gam3eya.Application.Features.Group.Commands.ActivateGroup
{
    public record ActivateGroupCommand(Guid Id) : IRequest<GroupResponse>;

    public class ActivateGroupCommandValidator : AbstractValidator<ActivateGroupCommand>
    {
        public ActivateGroupCommandValidator()
        {
            RuleFor(x => x.Id).NotEmpty().WithMessage("معرّف الجروب مطلوب.");
        }
    }

    public class ActivateGroupCommandHandler : IRequestHandler<ActivateGroupCommand, GroupResponse>
    {
        private const int MinimumActiveMembers = 2;

        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public ActivateGroupCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<GroupResponse> Handle(ActivateGroupCommand request, CancellationToken cancellationToken)
        {
            var group = await _unitOfWork.Repository<Domain.Entities.Group>()
                .GetByIdAsync(request.Id, cancellationToken)
                ?? throw new NotFoundException("Group", request.Id);

            await GroupAuthorizationGuard.EnsureCanManageAsync(
                _unitOfWork, _currentUser, request.Id, cancellationToken);

            if (group.Status is not (Status.Draft or Status.Pending))
            {
                throw new ConflictException(
                    $"لا يمكن تفعيل الجمعية وهي في حالة '{group.Status}'. يجب أن تكون Draft أو Pending.");
            }

            var activeMembers = await _unitOfWork.Repository<Domain.Entities.GroupMember>().FindAsync(
                m => m.GroupId == request.Id && m.Status == GroupMemberStatus.Active,
                cancellationToken);

            if (activeMembers.Count < MinimumActiveMembers)
            {
                throw new ConflictException(
                    $"لا يمكن تفعيل الجمعية بأقل من {MinimumActiveMembers} أعضاء نشطين.");
            }

            if (activeMembers.Any(m => m.ContributionAmount <= 0))
            {
                throw new ConflictException(
                    "كل عضو نشط يجب أن يكون له قيمة مساهمة أكبر من صفر قبل التفعيل.");
            }

            var orders = activeMembers
                .Select(m => m.CollectionOrder)
                .OrderBy(o => o)
                .ToList();

            var hasDuplicateOrder = orders.Count != orders.Distinct().Count();
            var isCompleteSequence = orders.SequenceEqual(
                Enumerable.Range(1, activeMembers.Count));

            if (hasDuplicateOrder || !isCompleteSequence)
            {
                throw new ConflictException(
                    "ترتيب استلام الأعضاء (CollectionOrder) غير مكتمل أو به تكرار. " +
                    "يجب أن يكون تسلسلاً فريدًا من 1 حتى عدد الأعضاء النشطين.");
            }

            var oldStatus = group.Status;
            group.Status = Status.Active;

            _unitOfWork.Repository<Domain.Entities.Group>().Update(group);

            await GroupAuditLogger.LogAsync(
                _unitOfWork,
                _currentUser,
                action: "GroupActivated",
                groupId: group.Id,
                oldValues: new { Status = oldStatus },
                newValues: new { Status = group.Status },
                cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return group.ToResponse() with { MembersCount = activeMembers.Count };
        }
    }
}
