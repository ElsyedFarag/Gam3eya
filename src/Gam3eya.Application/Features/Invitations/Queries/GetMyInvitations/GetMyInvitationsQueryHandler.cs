using FluentValidation;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Invitations.Common;
using Gam3eya.Application.Features.Invitations.Dtos;
using Gam3eya.Contracts.Constants;
using Gam3eya.Contracts.Responses;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Invitations.Queries.GetMyInvitations
{
    public record GetMyInvitationsQuery(
        int PageNumber,
        int PageSize,
        InvitationStatus? Status) : IRequest<PaginatedResponse<InvitationResponse>>;

    public class GetMyInvitationsQueryValidator
        : AbstractValidator<GetMyInvitationsQuery>
    {
        public GetMyInvitationsQueryValidator()
        {
            RuleFor(x => x.PageNumber)
                .GreaterThanOrEqualTo(1).WithMessage("رقم الصفحة يجب أن يكون 1 على الأقل.");

            RuleFor(x => x.PageSize)
                .GreaterThanOrEqualTo(1).WithMessage("حجم الصفحة يجب أن يكون 1 على الأقل.")
                .LessThanOrEqualTo(PaginationDefaults.MaxPageSize)
                .WithMessage($"حجم الصفحة يجب ألا يتجاوز {PaginationDefaults.MaxPageSize}.");
        }
    }

    public class GetMyInvitationsQueryHandler
        : IRequestHandler<GetMyInvitationsQuery, PaginatedResponse<InvitationResponse>>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetMyInvitationsQueryHandler(
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<PaginatedResponse<InvitationResponse>> Handle(
            GetMyInvitationsQuery request,
            CancellationToken cancellationToken)
        {
            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var query = _unitOfWork.Repository<Domain.Entities.Invitation>()
                .Query().AsNoTracking()
                .Where(i => i.InvitedUserId == userId);

            if (request.Status is not null)
            {
                query = query.Where(i => i.Status == request.Status);
            }

            var totalCount = await query.CountAsync(cancellationToken);

            var pageSize = Math.Min(request.PageSize, PaginationDefaults.MaxPageSize);
            var pageNumber = Math.Max(request.PageNumber, 1);

            var invitations = await query
                .OrderByDescending(i => i.CreatedAt)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Include(i => i.Group)
                .Include(i => i.InvitedUser)
                .ToListAsync(cancellationToken);

            var items = invitations
                .Select(InvitationMappingExtensions.ToResponse)
                .ToList();

            return PaginatedResponse<InvitationResponse>.Create(
                items,
                pageNumber,
                pageSize,
                totalCount);
        }
    }
}