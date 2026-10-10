using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Wallet.Dtos;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Wallet.Queries.GetMyWalletWithdrawals
{
    /// <summary>The caller's own most recent withdrawal requests, newest first.</summary>
    public record GetMyWalletWithdrawalsQuery(int Limit = 10) : IRequest<IReadOnlyList<MyWalletWithdrawalResponse>>;

    public class GetMyWalletWithdrawalsQueryHandler
        : IRequestHandler<GetMyWalletWithdrawalsQuery, IReadOnlyList<MyWalletWithdrawalResponse>>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetMyWalletWithdrawalsQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<IReadOnlyList<MyWalletWithdrawalResponse>> Handle(
            GetMyWalletWithdrawalsQuery request,
            CancellationToken cancellationToken)
        {
            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var limit = Math.Clamp(request.Limit, 1, 50);

            return await _unitOfWork.Repository<Domain.Entities.WalletWithdrawalRequest>()
                .Query()
                .AsNoTracking()
                .Where(w => w.UserId == userId)
                .OrderByDescending(w => w.CreatedAt)
                .Take(limit)
                .Select(w => new MyWalletWithdrawalResponse(
                    w.Id,
                    w.Amount,
                    w.Method.ToString(),
                    w.Destination,
                    w.Status.ToString(),
                    w.RejectionReason,
                    w.CreatedAt,
                    w.ReviewedAt))
                .ToListAsync(cancellationToken);
        }
    }
}
