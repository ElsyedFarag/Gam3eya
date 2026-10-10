using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Contracts.Constants;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Support.Dtos;
using Gam3eya.Domain.Entities;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Support.Queries;

public record GetSupportStatsQuery : IRequest<SupportStatsResponse>;

public class GetSupportStatsQueryHandler : IRequestHandler<GetSupportStatsQuery, SupportStatsResponse>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;

    public GetSupportStatsQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
    {
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<SupportStatsResponse> Handle(
        GetSupportStatsQuery request,
        CancellationToken cancellationToken)
    {
        if (!_currentUser.HasPermission(Permissions.SupportHandle))
        {
            throw new UnauthorizedAccessException("Support statistics are restricted to support staff.");
        }

        var tickets = _unitOfWork.Repository<SupportTicket>().Query().AsNoTracking();

        var byStatus = await tickets
            .GroupBy(t => t.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        int Count(SupportTicketStatus s) => byStatus.FirstOrDefault(x => x.Status == s)?.Count ?? 0;

        var unassignedActive = await tickets.CountAsync(
            t => t.AssignedToUserId == null
                 && (t.Status == SupportTicketStatus.Open || t.Status == SupportTicketStatus.InProgress),
            cancellationToken);

        var ratedCount = await tickets.CountAsync(t => t.Rating != null, cancellationToken);

        // Cast to a nullable double so an empty set averages to null
        // instead of throwing "sequence contains no elements".
        var average = await tickets
            .Where(t => t.Rating != null)
            .AverageAsync(t => (double?)t.Rating, cancellationToken);

        return new SupportStatsResponse(
            Count(SupportTicketStatus.Open),
            Count(SupportTicketStatus.InProgress),
            Count(SupportTicketStatus.WaitingForCustomer),
            Count(SupportTicketStatus.Resolved),
            Count(SupportTicketStatus.Closed),
            unassignedActive,
            average is null ? null : Math.Round(average.Value, 2),
            ratedCount);
    }
}
