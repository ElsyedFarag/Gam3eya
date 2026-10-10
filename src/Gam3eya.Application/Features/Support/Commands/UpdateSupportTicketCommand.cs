using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Support.Common;
using Gam3eya.Contracts.Constants;
using Gam3eya.Domain.Entities;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Identity;

namespace Gam3eya.Application.Features.Support.Commands;

/// <summary>
/// Staff-only: change a ticket's status, priority and/or assignee. Every
/// field is optional, but at least one must be present.
/// </summary>
public record UpdateSupportTicketCommand(
    Guid TicketId,
    SupportTicketStatus? Status,
    SupportTicketPriority? Priority,
    Guid? AssignedToUserId,
    bool ClearAssignment) : IRequest;

public class UpdateSupportTicketCommandValidator : AbstractValidator<UpdateSupportTicketCommand>
{
    public UpdateSupportTicketCommandValidator()
    {
        RuleFor(x => x.TicketId).NotEmpty();

        RuleFor(x => x.Status)
            .IsInEnum().When(x => x.Status is not null)
            .WithMessage("حالة التذكرة غير صحيحة.");

        RuleFor(x => x.Priority)
            .IsInEnum().When(x => x.Priority is not null)
            .WithMessage("أولوية التذكرة غير صحيحة.");

        RuleFor(x => x)
            .Must(x => x.Status is not null
                       || x.Priority is not null
                       || x.AssignedToUserId is not null
                       || x.ClearAssignment)
            .WithMessage("لم يتم تحديد أي تعديل.");

        RuleFor(x => x)
            .Must(x => !(x.ClearAssignment && x.AssignedToUserId is not null))
            .WithMessage("لا يمكن تعيين مسؤول وإلغاء التعيين في نفس الوقت.");
    }
}

public class UpdateSupportTicketCommandHandler : IRequestHandler<UpdateSupportTicketCommand>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;
    private readonly UserManager<ApplicationUser> _userManager;

    public UpdateSupportTicketCommandHandler(
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUser,
        UserManager<ApplicationUser> userManager)
    {
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _userManager = userManager;
    }

    public async Task Handle(UpdateSupportTicketCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.HasPermission(Permissions.SupportHandle))
        {
            throw new UnauthorizedAccessException("Managing support tickets is restricted to support staff.");
        }

        var ticket = await _unitOfWork.Repository<SupportTicket>()
            .GetByIdAsync(request.TicketId, cancellationToken)
            ?? throw new NotFoundException("SupportTicket", request.TicketId);

        if (request.Priority is { } priority)
        {
            ticket.Priority = priority;
        }

        if (request.ClearAssignment)
        {
            ticket.AssignedToUserId = null;
        }
        else if (request.AssignedToUserId is { } assigneeId)
        {
            var assignee = await _userManager.FindByIdAsync(assigneeId.ToString());

            if (assignee is null
                || !assignee.IsActive
                || !(await _userManager.IsInRoleAsync(assignee, Roles.Admin)
                     || await _userManager.IsInRoleAsync(assignee, Roles.SuperAdmin)))
            {
                throw new Gam3eya.Application.Common.Exceptions.ValidationException("يمكن تعيين التذكرة لأحد أعضاء فريق الدعم النشطين فقط.");
            }

            ticket.AssignedToUserId = assigneeId;
        }

        if (request.Status is { } newStatus && newStatus != ticket.Status)
        {
            var now = DateTime.UtcNow;
            var previous = ticket.Status;
            ticket.Status = newStatus;

            switch (newStatus)
            {
                case SupportTicketStatus.Resolved:
                    ticket.ResolvedAt = now;
                    ticket.ClosedAt = null;
                    break;

                case SupportTicketStatus.Closed:
                    ticket.ResolvedAt ??= now;
                    ticket.ClosedAt = now;
                    break;

                default:
                    // Reopening (Open / InProgress / WaitingForCustomer)
                    // from a finished state clears the finished markers.
                    ticket.ResolvedAt = null;
                    ticket.ClosedAt = null;
                    break;
            }

            var ticketNumber = SupportTicketNumber.Format(ticket.Number);

            if (newStatus == SupportTicketStatus.Resolved)
            {
                await SupportHelpers.NotifyAsync(
                    _unitOfWork,
                    ticket.UserId,
                    "تم حل تذكرتك",
                    $"تم حل التذكرة {ticketNumber}. يمكنك تقييم خدمة الدعم، ولو المشكلة لسه موجودة ردّ على التذكرة لإعادة فتحها.",
                    cancellationToken);
            }
            else if (newStatus == SupportTicketStatus.Closed && previous != SupportTicketStatus.Closed)
            {
                await SupportHelpers.NotifyAsync(
                    _unitOfWork,
                    ticket.UserId,
                    "تم إغلاق تذكرتك",
                    $"تم إغلاق التذكرة {ticketNumber}.",
                    cancellationToken);
            }
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
