using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Wallet.Dtos;
using Gam3eya.Contracts.Responses;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Wallet.Queries.GetMyWalletTransactions
{
    public record GetMyWalletTransactionsQuery(int PageNumber = 1, int PageSize = 20)
        : IRequest<PaginatedResponse<WalletTransactionResponse>>;

    public class GetMyWalletTransactionsQueryHandler
        : IRequestHandler<GetMyWalletTransactionsQuery, PaginatedResponse<WalletTransactionResponse>>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetMyWalletTransactionsQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<PaginatedResponse<WalletTransactionResponse>> Handle(
            GetMyWalletTransactionsQuery request,
            CancellationToken cancellationToken)
        {
            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var query = _unitOfWork.Repository<Domain.Entities.WalletTransaction>()
                .Query().AsNoTracking()
                .Where(t => t.UserId == userId)
                .OrderByDescending(t => t.CreatedAt);

            var totalCount = await query.CountAsync(cancellationToken);

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(t => new WalletTransactionResponse(
                    t.Id, t.Type.ToString(), t.Amount, t.BalanceAfter, t.Description, t.CreatedAt))
                .ToListAsync(cancellationToken);

            return PaginatedResponse<WalletTransactionResponse>.Create(
                items, request.PageNumber, request.PageSize, totalCount);
        }
    }
}
