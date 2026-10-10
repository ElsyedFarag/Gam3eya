using FluentValidation;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Group.Dtos;
using Gam3eya.Application.Features.Kyc.Common;
using Gam3eya.Application.Features.Subscriptions.Common;
using Gam3eya.Domain.Enums;
using MediatR;

namespace Gam3eya.Application.Features.Group.Commands.CreateGroup
{
    public record CreateGroupCommand(
        string Name,
        string? Description,
        decimal ContributionAmount,
        Frequency Frequency,
        DateTime StartDate,
        DateTime? EndDate,
        Currency Currency) : IRequest<GroupResponse>;

    public class CreateGroupCommandValidator : AbstractValidator<CreateGroupCommand>
    {
        public CreateGroupCommandValidator()
        {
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
                .NotEmpty().WithMessage("تاريخ البداية مطلوب.")
                .Must(date => date.Date >= DateTime.UtcNow.Date)
                .WithMessage("تاريخ البداية يجب ألا يكون في الماضي.");

            RuleFor(x => x.EndDate)
                .GreaterThan(x => x.StartDate)
                .WithMessage("تاريخ النهاية يجب أن يكون بعد تاريخ البداية.")
                .When(x => x.EndDate.HasValue);
        }
    }

    public class CreateGroupCommandHandler : IRequestHandler<CreateGroupCommand, GroupResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public CreateGroupCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<GroupResponse> Handle(CreateGroupCommand request, CancellationToken cancellationToken)
        {
            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            await SubscriptionLimitGuard.EnsureCanCreateGroupAsync(_unitOfWork, userId, cancellationToken);

            // The Owner is the one collecting everyone's money in a
            // ROSCA, so a "large" group's identity check applies to them
            // even though they're not "joining" anything - they become a
            // GroupMember (Role=Owner) the same way anyone else does,
            // just below in this same handler.
            await KycGuard.EnsureVerifiedForLargeGroupAsync(
                _unitOfWork, userId, request.ContributionAmount, cancellationToken);

            var group = new Domain.Entities.Group
            {
                Name = request.Name,
                Description = request.Description,
                ContributionAmount = request.ContributionAmount,
                Frequency = request.Frequency,
                Currency = request.Currency,
                Status = Status.Draft,
                StartDate = request.StartDate,
                EndDate = request.EndDate,
            };

            await _unitOfWork.Repository<Domain.Entities.Group>()
                .AddAsync(group, cancellationToken);

            // The creator automatically becomes the group's Owner so the
            // group always has at least one manager able to configure and
            // activate it. Further members are managed by the (separate)
            // Members feature.
            var ownerMember = new Domain.Entities.GroupMember
            {
                GroupId = group.Id,
                UserId = userId,
                Role = GroupMemberRole.Owner,
                Status = GroupMemberStatus.Active,
                JoinDate = DateTime.UtcNow,
                CollectionOrder = 1,
                ContributionAmount = request.ContributionAmount,
            };

            await _unitOfWork.Repository<Domain.Entities.GroupMember>()
                .AddAsync(ownerMember, cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return group.ToResponse() with { MembersCount = 1 };
        }
    }
}
