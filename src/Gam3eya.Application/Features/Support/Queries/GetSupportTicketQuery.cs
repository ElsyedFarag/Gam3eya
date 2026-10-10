using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Contracts.Constants;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Support.Common;
using Gam3eya.Application.Features.Support.Dtos;
using Gam3eya.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Support.Queries;

public record GetSupportTicketQuery(Guid TicketId) : IRequest<SupportTicketDetailResponse>;

/// <summary>
/// One handler for both audiences. The ticket's owner sees their own
/// conversation minus staff-only internal notes and minus their own
/// contact details echoed back; staff see everything. Anyone else gets a
/// 404 (not 403), same convention as everywhere else in this app, so
/// ticket ids can't be probed for existence.
/// </summary>
public class GetSupportTicketQueryHandler
    : IRequestHandler<GetSupportTicketQuery, SupportTicketDetailResponse>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;

    public GetSupportTicketQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
    {
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<SupportTicketDetailResponse> Handle(
        GetSupportTicketQuery request,
        CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId
            ?? throw new UnauthorizedAccessException("Authentication is required.");

        var isStaff = _currentUser.HasPermission(Permissions.SupportHandle);

        var ticket = await _unitOfWork.Repository<SupportTicket>()
            .Query().AsNoTracking()
            .Include(t => t.User)
            .Include(t => t.AssignedToUser)
            .FirstOrDefaultAsync(t => t.Id == request.TicketId, cancellationToken);

        if (ticket is null || (!isStaff && ticket.UserId != userId))
        {
            throw new NotFoundException("SupportTicket", request.TicketId);
        }

        var messagesQuery = _unitOfWork.Repository<SupportTicketMessage>()
            .Query().AsNoTracking()
            .Where(m => m.TicketId == ticket.Id);

        if (!isStaff)
        {
            messagesQuery = messagesQuery.Where(m => !m.IsInternalNote);
        }

        var messages = await messagesQuery
            .OrderBy(m => m.CreatedAt)
            .Select(m => new SupportMessageResponse(
                m.Id,
                m.SenderUserId,
                m.Sender.FirstName + " " + m.Sender.LastName,
                m.IsFromStaff,
                m.IsInternalNote,
                m.Body,
                m.CreatedAt))
            .ToListAsync(cancellationToken);

        return new SupportTicketDetailResponse(
            ticket.Id,
            ticket.Number,
            SupportTicketNumber.Format(ticket.Number),
            ticket.Subject,
            ticket.Category,
            ticket.Priority,
            ticket.Status,
            ticket.CreatedAt,
            ticket.LastMessageAt,
            ticket.ResolvedAt,
            ticket.ClosedAt,
            ticket.Rating,
            ticket.RatingComment,
            ticket.UserId,
            SupportHelpers.FullName(ticket.User),
            isStaff ? ticket.User.Email : null,
            isStaff ? ticket.User.PhoneNumber : null,
            ticket.AssignedToUserId,
            ticket.AssignedToUser is null ? null : SupportHelpers.FullName(ticket.AssignedToUser),
            messages);
    }
}
