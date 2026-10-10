using FluentValidation;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Support.Common;
using Gam3eya.Application.Features.Support.Dtos;
using Gam3eya.Contracts.Constants;
using Gam3eya.Contracts.Responses;
using Gam3eya.Domain.Entities;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Support.Queries;

public record GetMySupportTicketsQuery(
    int PageNumber,
    int PageSize,
    SupportTicketStatus? Status) : IRequest<PaginatedResponse<SupportTicketListItem>>;

public class GetMySupportTicketsQueryValidator : AbstractValidator<GetMySupportTicketsQuery>
{
    public GetMySupportTicketsQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).GreaterThanOrEqualTo(1).LessThanOrEqualTo(PaginationDefaults.MaxPageSize);
    }
}

public class GetMySupportTicketsQueryHandler
    : IRequestHandler<GetMySupportTicketsQuery, PaginatedResponse<SupportTicketListItem>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;

    public GetMySupportTicketsQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
    {
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<PaginatedResponse<SupportTicketListItem>> Handle(
        GetMySupportTicketsQuery request,
        CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId
            ?? throw new UnauthorizedAccessException("Authentication is required.");

        var query = _unitOfWork.Repository<SupportTicket>()
            .Query().AsNoTracking()
            .Where(t => t.UserId == userId);

        if (request.Status is { } status)
        {
            query = query.Where(t => t.Status == status);
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var pageSize = Math.Min(request.PageSize, PaginationDefaults.MaxPageSize);
        var pageNumber = Math.Max(request.PageNumber, 1);

        var rows = await query
            .OrderByDescending(t => t.LastMessageAt)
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
            })
            .ToListAsync(cancellationToken);

        var items = rows
            .Select(t => new SupportTicketListItem(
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
                t.Rating))
            .ToList();

        return PaginatedResponse<SupportTicketListItem>.Create(items, pageNumber, pageSize, totalCount);
    }
}
