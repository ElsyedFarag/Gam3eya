using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Contracts.Constants;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Wallet.Common;
using Gam3eya.Application.Features.Wallet.Dtos;
using Gam3eya.Contracts.Responses;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Wallet.Queries.GetInstaPayTopUpReviews
{
    /// <summary>Admin queue of manual InstaPay top-ups; defaults to the ones waiting for verification.</summary>
    public record GetInstaPayTopUpReviewsQuery(
        int PageNumber = 1,
        int PageSize = 20,
        PaymentGatewayTransactionStatus Status = PaymentGatewayTransactionStatus.UnderReview
    ) : IRequest<PaginatedResponse<AdminInstaPayTopUpListItem>>;

    public class GetInstaPayTopUpReviewsQueryHandler
        : IRequestHandler<GetInstaPayTopUpReviewsQuery, PaginatedResponse<AdminInstaPayTopUpListItem>>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetInstaPayTopUpReviewsQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<PaginatedResponse<AdminInstaPayTopUpListItem>> Handle(
            GetInstaPayTopUpReviewsQuery request,
            CancellationToken cancellationToken)
        {
            if (!_currentUser.HasPermission(Permissions.WalletReview))
            {
                throw new UnauthorizedAccessException("Viewing InstaPay top-ups is restricted to administrators.");
            }

            var query = _unitOfWork.Repository<Domain.Entities.WalletTopUpTransaction>()
                .Query().AsNoTracking()
                .Where(t => t.Provider == PaymentGatewayProvider.InstaPay && t.Status == request.Status)
                .OrderBy(t => t.CreatedAt);

            var totalCount = await query.CountAsync(cancellationToken);

            var rows = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(t => new
                {
                    t.Id,
                    t.UserId,
                    FullName = t.User.FirstName + " " + t.User.LastName,
                    t.User.Email,
                    t.Amount,
                    t.ProviderTransactionId,
                    t.Status,
                    t.FailureReason,
                    t.CreatedAt,
                    t.UpdatedAt,
                })
                .ToListAsync(cancellationToken);

            var items = rows
                .Select(r => new AdminInstaPayTopUpListItem(
                    r.Id,
                    r.UserId,
                    r.FullName,
                    r.Email ?? string.Empty,
                    r.Amount,
                    InstaPayReference.FromStorage(r.ProviderTransactionId),
                    r.Status.ToString(),
                    r.FailureReason,
                    r.CreatedAt,
                    r.Status is PaymentGatewayTransactionStatus.Completed or PaymentGatewayTransactionStatus.Failed ? r.UpdatedAt : null))
                .ToList();

            return PaginatedResponse<AdminInstaPayTopUpListItem>.Create(
                items, request.PageNumber, request.PageSize, totalCount);
        }
    }
}
