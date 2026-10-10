using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Contracts.Constants;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Kyc.Dtos;
using Gam3eya.Contracts.Responses;
using Gam3eya.Domain.Entities;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Kyc.Queries.GetPendingKycVerifications
{
    /// <summary>Defaults to Pending only (the actual review queue) - pass a different status to browse history instead.</summary>
    public record GetPendingKycVerificationsQuery(
        int PageNumber = 1,
        int PageSize = 20,
        KycStatus Status = KycStatus.Pending
    ) : IRequest<PaginatedResponse<AdminKycVerificationListItem>>;

    public class GetPendingKycVerificationsQueryHandler
        : IRequestHandler<GetPendingKycVerificationsQuery, PaginatedResponse<AdminKycVerificationListItem>>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetPendingKycVerificationsQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<PaginatedResponse<AdminKycVerificationListItem>> Handle(
            GetPendingKycVerificationsQuery request,
            CancellationToken cancellationToken)
        {
            if (!_currentUser.HasPermission(Permissions.KycReview))
            {
                throw new UnauthorizedAccessException("Viewing KYC submissions is restricted to administrators.");
            }

            var query = _unitOfWork.Repository<KycVerification>()
                .Query().AsNoTracking()
                .Where(k => k.Status == request.Status)
                .OrderBy(k => k.SubmittedAt); // oldest-first - a review queue, first in first served

            var totalCount = await query.CountAsync(cancellationToken);

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(k => new AdminKycVerificationListItem(
                    k.Id,
                    k.UserId,
                    k.User.FirstName + " " + k.User.LastName,
                    k.User.Email!,
                    k.FullNameOnId,
                    k.Status.ToString(),
                    k.SubmittedAt))
                .ToListAsync(cancellationToken);

            return PaginatedResponse<AdminKycVerificationListItem>.Create(
                items, request.PageNumber, request.PageSize, totalCount);
        }
    }
}
