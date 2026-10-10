using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Domain.Entities;
using Gam3eya.Domain.Enums;
using MediatR;

namespace Gam3eya.Application.Features.Support.Commands;

/// <summary>The ticket's owner closing their own ticket ("my problem is solved / no longer relevant").</summary>
public record CloseSupportTicketCommand(Guid TicketId) : IRequest;

public class CloseSupportTicketCommandHandler : IRequestHandler<CloseSupportTicketCommand>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;

    public CloseSupportTicketCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
    {
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task Handle(CloseSupportTicketCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId
            ?? throw new UnauthorizedAccessException("Authentication is required.");

        var ticket = await _unitOfWork.Repository<SupportTicket>()
            .GetByIdAsync(request.TicketId, cancellationToken);

        if (ticket is null || ticket.UserId != userId)
        {
            throw new NotFoundException("SupportTicket", request.TicketId);
        }

        if (ticket.Status == SupportTicketStatus.Closed)
        {
            throw new ConflictException("هذه التذكرة مغلقة بالفعل.");
        }

        var now = DateTime.UtcNow;
        ticket.Status = SupportTicketStatus.Closed;
        ticket.ClosedAt = now;
        ticket.ResolvedAt ??= now;

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
