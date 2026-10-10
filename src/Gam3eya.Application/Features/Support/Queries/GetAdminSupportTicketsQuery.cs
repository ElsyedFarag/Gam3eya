using FluentValidation;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Support.Common;
using Gam3eya.Application.Features.Support.Dtos;
using Gam3eya.Contracts.Constants;
using Gam3eya.Contracts.Responses;
using Gam3eya.Domain.Entities;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Support.Queries;

public record GetAdminSupportTicketsQuery(
    int PageNumber,
    int PageSize,
    SupportTicketStatus? Status,
    SupportTicketPriority? Priority,
    SupportTicketCategory? Category,
    string? Assignee,
    string? Search) : IRequest<PaginatedResponse<AdminSupportTicketListItem>>;

public class GetAdminSupportTicketsQueryValidator : AbstractValidator<GetAdminSupportTicketsQuery>
{
    public GetAdminSupportTicketsQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).GreaterThanOrEqualTo(1).LessThanOrEqualTo(PaginationDefaults.MaxPageSize);
        RuleFor(x => x.Search).MaximumLength(100);
    }
}

public class GetAdminSupportTicketsQueryHandler
    : IRequestHandler<GetAdminSupportTicketsQuery, PaginatedResponse<AdminSupportTicketListItem>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;

    public GetAdminSupportTicketsQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
    {
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<PaginatedResponse<AdminSupportTicketListItem>> Handle(
        GetAdminSupportTicketsQuery request,
        CancellationToken cancellationToken)
    {
        if (!_currentUser.HasPermission(Permissions.SupportHandle))
        {
            throw new UnauthorizedAccessException("The support queue is restricted to support staff.");
        }

        var query = _unitOfWork.Repository<SupportTicket>().Query().AsNoTracking();

        if (request.Status is { } status)
        {
            query = query.Where(t => t.Status == status);
        }

        if (request.Priority is { } priority)
        {
            query = query.Where(t => t.Priority == priority);
        }

        if (request.Category is { } category)
        {
            query = query.Where(t => t.Category == category);
        }

        if (string.Equals(request.Assignee, "unassigned", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(t => t.AssignedToUserId == null);
        }
        else if (string.Equals(request.Assignee, "me", StringComparison.OrdinalIgnoreCase)
                 && _currentUser.UserId is { } me)
        {
            query = query.Where(t => t.AssignedToUserId == me);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();

            // "TKT-000042", "000042" and "42" all mean ticket number 42 - but
            // only when the term is *shaped* like a ticket number, so that
            // searching a name/email that merely contains a digit
            // ("ahmed2") doesn't also drag in ticket #2.
            var looksLikeTicketNumber = term.StartsWith("tkt", StringComparison.Ordinal)
                                        || term.All(char.IsDigit);
            var digits = new string(term.Where(char.IsDigit).ToArray());
            int? ticketNumber = looksLikeTicketNumber && int.TryParse(digits, out var parsed) ? parsed : null;

            query = query.Where(t =>
                t.Subject.ToLower().Contains(term)
                || t.User.FirstName.ToLower().Contains(term)
                || t.User.LastName.ToLower().Contains(term)
                || (t.User.Email != null && t.User.Email.ToLower().Contains(term))
                || (ticketNumber != null && t.Number == ticketNumber));
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var pageSize = Math.Min(request.PageSize, PaginationDefaults.MaxPageSize);
        var pageNumber = Math.Max(request.PageNumber, 1);

        // Urgent/high priority first, then oldest activity first within a
        // priority - a support queue is worked from the top, and the ticket
        // that has been waiting longest is the one most at risk.
        var rows = await query
            .OrderByDescending(t => t.Status != SupportTicketStatus.Closed && t.Status != SupportTicketStatus.Resolved)
            .ThenByDescending(t => t.Priority)
            .ThenBy(t => t.LastMessageAt)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(t => new
            {
                t.Id,
                t.Number,
                t.Subject,
                t.Category,
                t.Priority,
                t.Status,
                t.CreatedAt,
                t.LastMessageAt,
                t.LastMessageFromStaff,
                t.Rating,
                t.UserId,
                UserFirstName = t.User.FirstName,
                UserLastName = t.User.LastName,
                UserEmail = t.User.Email,
                t.AssignedToUserId,
                AssigneeFirstName = t.AssignedToUser != null ? t.AssignedToUser.FirstName : null,
                AssigneeLastName = t.AssignedToUser != null ? t.AssignedToUser.LastName : null,
            })
            .ToListAsync(cancellationToken);

        var items = rows
            .Select(t => new AdminSupportTicketListItem(
                t.Id,
                t.Number,
                SupportTicketNumber.Format(t.Number),
                t.Subject,
                t.Category,
                t.Priority,
                t.Status,
                t.CreatedAt,
                t.LastMessageAt,
                t.LastMessageFromStaff,
                t.Rating,
                t.UserId,
                $"{t.UserFirstName} {t.UserLastName}".Trim(),
                t.UserEmail,
                t.AssignedToUserId,
                t.AssignedToUserId is null ? null : $"{t.AssigneeFirstName} {t.AssigneeLastName}".Trim()))
            .ToList();

        return PaginatedResponse<AdminSupportTicketListItem>.Create(items, pageNumber, pageSize, totalCount);
    }
}
