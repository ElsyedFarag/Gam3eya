using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Support.Common;
using Gam3eya.Application.Features.Support.Dtos;
using Gam3eya.Domain.Entities;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Identity;

namespace Gam3eya.Application.Features.Support.Commands;

public record CreateSupportTicketCommand(
    string Subject,
    SupportTicketCategory Category,
    string Message) : IRequest<CreatedSupportTicketResponse>;

public class CreateSupportTicketCommandValidator : AbstractValidator<CreateSupportTicketCommand>
{
    public CreateSupportTicketCommandValidator()
    {
        RuleFor(x => x.Subject)
            .NotEmpty().WithMessage("عنوان التذكرة مطلوب.")
            .MaximumLength(150).WithMessage("عنوان التذكرة يجب ألا يتجاوز 150 حرفًا.");

        RuleFor(x => x.Category)
            .IsInEnum().WithMessage("تصنيف التذكرة غير صحيح.");

        RuleFor(x => x.Message)
            .NotEmpty().WithMessage("وصف المشكلة مطلوب.")
            .MinimumLength(10).WithMessage("اكتب وصفًا أوضح للمشكلة (10 أحرف على الأقل).")
            .MaximumLength(4000).WithMessage("الرسالة يجب ألا تتجاوز 4000 حرف.");
    }
}

public class CreateSupportTicketCommandHandler
    : IRequestHandler<CreateSupportTicketCommand, CreatedSupportTicketResponse>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;
    private readonly UserManager<ApplicationUser> _userManager;

    public CreateSupportTicketCommandHandler(
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUser,
        UserManager<ApplicationUser> userManager)
    {
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _userManager = userManager;
    }

    public async Task<CreatedSupportTicketResponse> Handle(
        CreateSupportTicketCommand request,
        CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId
            ?? throw new UnauthorizedAccessException("Authentication is required.");

        var tickets = _unitOfWork.Repository<SupportTicket>();

        // Bounds how many unresolved tickets one account can have open at
        // once - stops a runaway script or a confused user from flooding
        // the support queue with duplicates, without stopping a real member
        // with a handful of separate problems. "Active" = not yet Resolved
        // or Closed.
        var activeCount = await tickets.CountAsync(
            t => t.UserId == userId
                 && t.Status != SupportTicketStatus.Resolved
                 && t.Status != SupportTicketStatus.Closed,
            cancellationToken);

        if (activeCount >= SupportHelpers.MaxActiveTicketsPerUser)
        {
            throw new ConflictException(
                $"لديك {activeCount} تذاكر مفتوحة بالفعل. برجاء انتظار الرد عليها أو إغلاق ما لم يعد مطلوبًا قبل فتح تذكرة جديدة.");
        }

        var now = DateTime.UtcNow;
        var body = request.Message.Trim();

        var ticket = new SupportTicket
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Subject = request.Subject.Trim(),
            Category = request.Category,
            Priority = SupportTicketPriority.Normal,
            Status = SupportTicketStatus.Open,
            LastMessageAt = now,
            LastMessageFromStaff = false,
        };

        var message = new SupportTicketMessage
        {
            Id = Guid.NewGuid(),
            TicketId = ticket.Id,
            SenderUserId = userId,
            Body = body,
            IsFromStaff = false,
            IsInternalNote = false,
        };

        await tickets.AddAsync(ticket, cancellationToken);
        await _unitOfWork.Repository<SupportTicketMessage>().AddAsync(message, cancellationToken);

        // Saved before notifying so ticket.Number (a database identity
        // value) is populated for the notification text.
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var ticketNumber = SupportTicketNumber.Format(ticket.Number);

        var staff = await SupportHelpers.GetActiveStaffAsync(_userManager);
        foreach (var member in staff)
        {
            await SupportHelpers.NotifyAsync(
                _unitOfWork,
                member.Id,
                "تذكرة دعم جديدة",
                $"تذكرة جديدة {ticketNumber}: {ticket.Subject}",
                cancellationToken);
        }

        if (staff.Count > 0)
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return new CreatedSupportTicketResponse(ticket.Id, ticket.Number, ticketNumber);
    }
}
