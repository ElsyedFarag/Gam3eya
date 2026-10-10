using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Contracts.Constants;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Wallet.Dtos;
using Gam3eya.Contracts.Responses;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Wallet.Queries.GetPendingWalletWithdrawals
{
    public record GetPendingWalletWithdrawalsQuery(
        int PageNumber = 1,
        int PageSize = 20,
        WalletWithdrawalStatus Status = WalletWithdrawalStatus.Pending
    ) : IRequest<PaginatedResponse<AdminWalletWithdrawalListItem>>;

    public class GetPendingWalletWithdrawalsQueryHandler
        : IRequestHandler<GetPendingWalletWithdrawalsQuery, PaginatedResponse<AdminWalletWithdrawalListItem>>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetPendingWalletWithdrawalsQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<PaginatedResponse<AdminWalletWithdrawalListItem>> Handle(
            GetPendingWalletWithdrawalsQuery request,
            CancellationToken cancellationToken)
        {
            if (!_currentUser.HasPermission(Permissions.WalletReview))
            {
                throw new UnauthorizedAccessException("Viewing wallet withdrawals is restricted to administrators.");
            }

            var query = _unitOfWork.Repository<Domain.Entities.WalletWithdrawalRequest>()
                .Query().AsNoTracking()
                .Where(w => w.Status == request.Status)
                .OrderBy(w => w.CreatedAt);

            var totalCount = await query.CountAsync(cancellationToken);

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(w => new AdminWalletWithdrawalListItem(
                    w.Id,
                    w.UserId,
                    w.User.FirstName + " " + w.User.LastName,
                    w.User.Email!,
                    w.Amount,
                    w.Method.ToString(),
                    w.Destination,
                    w.Status.ToString(),
                    w.CreatedAt))
                .ToListAsync(cancellationToken);

            return PaginatedResponse<AdminWalletWithdrawalListItem>.Create(
                items, request.PageNumber, request.PageSize, totalCount);
        }
    }
}
