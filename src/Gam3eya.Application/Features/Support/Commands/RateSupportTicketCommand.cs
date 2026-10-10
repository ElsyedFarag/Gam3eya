using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Domain.Entities;
using Gam3eya.Domain.Enums;
using MediatR;

namespace Gam3eya.Application.Features.Support.Commands;

public record RateSupportTicketCommand(Guid TicketId, int Rating, string? Comment) : IRequest;

public class RateSupportTicketCommandValidator : AbstractValidator<RateSupportTicketCommand>
{
    public RateSupportTicketCommandValidator()
    {
        RuleFor(x => x.TicketId).NotEmpty();

        RuleFor(x => x.Rating)
            .InclusiveBetween(1, 5).WithMessage("التقييم يجب أن يكون من 1 إلى 5.");

        RuleFor(x => x.Comment)
            .MaximumLength(1000).WithMessage("التعليق يجب ألا يتجاوز 1000 حرف.");
    }
}

public class RateSupportTicketCommandHandler : IRequestHandler<RateSupportTicketCommand>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;

    public RateSupportTicketCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
    {
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task Handle(RateSupportTicketCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId
            ?? throw new UnauthorizedAccessException("Authentication is required.");

        var ticket = await _unitOfWork.Repository<SupportTicket>()
            .GetByIdAsync(request.TicketId, cancellationToken);

        if (ticket is null || ticket.UserId != userId)
        {
            throw new NotFoundException("SupportTicket", request.TicketId);
        }

        if (ticket.Status is not (SupportTicketStatus.Resolved or SupportTicketStatus.Closed))
        {
            throw new ConflictException("يمكنك تقييم الخدمة بعد حل التذكرة أو إغلاقها فقط.");
        }

        // One rating per ticket, final - otherwise an owner could keep
        // re-rating to nudge the averages staff are judged by.
        if (ticket.Rating is not null)
        {
            throw new ConflictException("سبق أن قيّمت هذه التذكرة.");
        }

        ticket.Rating = request.Rating;
        ticket.RatingComment = string.IsNullOrWhiteSpace(request.Comment) ? null : request.Comment.Trim();
        ticket.RatedAt = DateTime.UtcNow;

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
