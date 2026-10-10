using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Contracts.Constants;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Support.Common;
using Gam3eya.Application.Features.Support.Dtos;
using Gam3eya.Domain.Entities;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Identity;

namespace Gam3eya.Application.Features.Support.Commands;

public record ReplyToSupportTicketCommand(
    Guid TicketId,
    string Body,
    bool IsInternalNote) : IRequest<SupportMessageResponse>;

public class ReplyToSupportTicketCommandValidator : AbstractValidator<ReplyToSupportTicketCommand>
{
    public ReplyToSupportTicketCommandValidator()
    {
        RuleFor(x => x.TicketId).NotEmpty();

        RuleFor(x => x.Body)
            .NotEmpty().WithMessage("نص الرسالة مطلوب.")
            .MaximumLength(4000).WithMessage("الرسالة يجب ألا تتجاوز 4000 حرف.");
    }
}

/// <summary>
/// Used by both sides of the conversation - the ticket's owner and
/// support staff - since a reply is the same operation either way; what
/// differs (who is allowed, which status transition applies, who gets
/// notified) is decided here from the caller's role, not by two separate
/// endpoints that could drift apart.
/// </summary>
public class ReplyToSupportTicketCommandHandler
    : IRequestHandler<ReplyToSupportTicketCommand, SupportMessageResponse>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;
    private readonly UserManager<ApplicationUser> _userManager;

    public ReplyToSupportTicketCommandHandler(
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUser,
        UserManager<ApplicationUser> userManager)
    {
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _userManager = userManager;
    }

    public async Task<SupportMessageResponse> Handle(
        ReplyToSupportTicketCommand request,
        CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId
            ?? throw new UnauthorizedAccessException("Authentication is required.");

        var isStaff = _currentUser.HasPermission(Permissions.SupportHandle);

        var ticket = await _unitOfWork.Repository<SupportTicket>()
            .GetByIdAsync(request.TicketId, cancellationToken);

        // 404 - not 403 - for someone else's ticket, so ticket ids can't
        // be probed for existence (same convention as GroupAuthorizationGuard).
        if (ticket is null || (!isStaff && ticket.UserId != userId))
        {
            throw new NotFoundException("SupportTicket", request.TicketId);
        }

        if (request.IsInternalNote && !isStaff)
        {
            throw new ForbiddenException("الملاحظات الداخلية متاحة لفريق الدعم فقط.");
        }

        if (ticket.Status == SupportTicketStatus.Closed)
        {
            throw new ConflictException(
                isStaff
                    ? "هذه التذكرة مغلقة. أعد فتحها أولًا قبل الرد."
                    : "هذه التذكرة مغلقة. برجاء فتح تذكرة جديدة.");
        }

        var messageCount = await _unitOfWork.Repository<SupportTicketMessage>()
            .CountAsync(m => m.TicketId == ticket.Id, cancellationToken);

        if (messageCount >= SupportHelpers.MaxMessagesPerTicket)
        {
            throw new ConflictException(
                "وصلت هذه التذكرة للحد الأقصى من الرسائل. برجاء فتح تذكرة جديدة لمتابعة الموضوع.");
        }

        var now = DateTime.UtcNow;
        var isInternal = request.IsInternalNote;

        var message = new SupportTicketMessage
        {
            Id = Guid.NewGuid(),
            TicketId = ticket.Id,
            SenderUserId = userId,
            Body = request.Body.Trim(),
            IsFromStaff = isStaff,
            IsInternalNote = isInternal,
        };

        await _unitOfWork.Repository<SupportTicketMessage>().AddAsync(message, cancellationToken);

        // An internal note is invisible to the member, so it must not move
        // anything the member can see (last-activity time, status) or
        // notify them - it is purely a staff scratchpad.
        if (!isInternal)
        {
            ticket.LastMessageAt = now;
            ticket.LastMessageFromStaff = isStaff;

            var ticketNumber = SupportTicketNumber.Format(ticket.Number);

            if (isStaff)
            {
                // First staff reply claims an unassigned ticket, so the
                // queue shows who is handling it.
                ticket.AssignedToUserId ??= userId;

                if (ticket.Status is SupportTicketStatus.Open or SupportTicketStatus.InProgress)
                {
                    ticket.Status = SupportTicketStatus.WaitingForCustomer;
                }

                await SupportHelpers.NotifyAsync(
                    _unitOfWork,
                    ticket.UserId,
                    "رد جديد على تذكرتك",
                    $"ردّ فريق الدعم على تذكرتك {ticketNumber}.",
                    cancellationToken);
            }
            else
            {
                if (ticket.Status == SupportTicketStatus.Resolved)
                {
                    // The member says it isn't actually solved.
                    ticket.Status = SupportTicketStatus.Open;
                    ticket.ResolvedAt = null;
                }
                else if (ticket.Status == SupportTicketStatus.WaitingForCustomer)
                {
                    ticket.Status = ticket.AssignedToUserId is null
                        ? SupportTicketStatus.Open
                        : SupportTicketStatus.InProgress;
                }

                if (ticket.AssignedToUserId is { } assignee)
                {
                    await SupportHelpers.NotifyAsync(
                        _unitOfWork,
                        assignee,
                        "رد جديد من العميل",
                        $"رد العميل على التذكرة {ticketNumber}.",
                        cancellationToken);
                }
            }
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var sender = await _userManager.FindByIdAsync(userId.ToString());

        return new SupportMessageResponse(
            message.Id,
            userId,
            sender is null ? string.Empty : SupportHelpers.FullName(sender),
            message.IsFromStaff,
            message.IsInternalNote,
            message.Body,
            message.CreatedAt);
    }
}
