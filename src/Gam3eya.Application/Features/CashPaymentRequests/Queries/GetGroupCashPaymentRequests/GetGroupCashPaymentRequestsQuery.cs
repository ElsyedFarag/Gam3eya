using FluentValidation;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.CashPaymentRequests.Common;
using Gam3eya.Application.Features.CashPaymentRequests.Dtos;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Contracts.Constants;
using Gam3eya.Contracts.Responses;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.CashPaymentRequests.Queries.GetGroupCashPaymentRequests
{
    /// <summary>
    /// The collector/manager queue: a group's cash payment requests,
    /// defaulting to PendingConfirmation only (the ones actually needing
    /// action) unless a specific Status is requested. Any active member
    /// can view (same as GetGroupPayments) - not just the confirmers -
    /// so members can see the group's overall activity, but see
    /// ConfirmCashPaymentRequestCommand for who can actually act on one.
    /// </summary>
    public record GetGroupCashPaymentRequestsQuery(
        Guid GroupId,
        int PageNumber,
        int PageSize,
        CashPaymentRequestStatus? Status) : IRequest<PaginatedResponse<CashPaymentRequestResponse>>;

    public class GetGroupCashPaymentRequestsQueryValidator : AbstractValidator<GetGroupCashPaymentRequestsQuery>
    {
        public GetGroupCashPaymentRequestsQueryValidator()
        {
            RuleFor(x => x.GroupId).NotEmpty().WithMessage("معرّف الجروب مطلوب.");

            RuleFor(x => x.PageNumber)
                .GreaterThanOrEqualTo(1).WithMessage("رقم الصفحة يجب أن يكون 1 على الأقل.");

            RuleFor(x => x.PageSize)
                .GreaterThanOrEqualTo(1).WithMessage("حجم الصفحة يجب أن يكون 1 على الأقل.")
                .LessThanOrEqualTo(PaginationDefaults.MaxPageSize)
                .WithMessage($"حجم الصفحة يجب ألا يتجاوز {PaginationDefaults.MaxPageSize}.");
        }
    }

    public class GetGroupCashPaymentRequestsQueryHandler
        : IRequestHandler<GetGroupCashPaymentRequestsQuery, PaginatedResponse<CashPaymentRequestResponse>>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetGroupCashPaymentRequestsQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<PaginatedResponse<CashPaymentRequestResponse>> Handle(
            GetGroupCashPaymentRequestsQuery request,
            CancellationToken cancellationToken)
        {
            await GroupAuthorizationGuard.EnsureCanViewAsync(
                _unitOfWork, _currentUser, request.GroupId, cancellationToken);

            var query = _unitOfWork.Repository<Domain.Entities.CashPaymentRequest>()
                .Query().AsNoTracking()
                .Where(r => r.GroupId == request.GroupId);

            query = request.Status is not null
                ? query.Where(r => r.Status == request.Status.Value)
                : query.Where(r => r.Status == CashPaymentRequestStatus.PendingConfirmation);

            var totalCount = await query.CountAsync(cancellationToken);

            var pageSize = Math.Min(request.PageSize, PaginationDefaults.MaxPageSize);
            var pageNumber = Math.Max(request.PageNumber, 1);

            var items = await query
                .OrderByDescending(r => r.CreatedAt)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Include(r => r.Group)
                .Include(r => r.GroupMember).ThenInclude(m => m.User)
                .Include(r => r.RequestedByUser)
                .Include(r => r.ConfirmedByUser)
                .Include(r => r.RejectedByUser)
                .ToListAsync(cancellationToken);

            var responses = items.Select(r => r.ToResponse()).ToList();

            return PaginatedResponse<CashPaymentRequestResponse>.Create(
                responses,
                pageNumber,
                pageSize,
                totalCount);
        }
    }
}
