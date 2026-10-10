using FluentValidation;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Payments.Dtos;
using Gam3eya.Contracts.Constants;
using Gam3eya.Contracts.Responses;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Payments.Queries.GetGroupPayments
{
    public record GetGroupPaymentsQuery(
        Guid GroupId,
        int PageNumber,
        int PageSize,
        Guid? MemberId,
        PaymentMethod? PaymentMethod,
        bool? IsReversed,
        DateTime? From,
        DateTime? To) : IRequest<PaginatedResponse<PaymentResponse>>;

    public class GetGroupPaymentsQueryValidator : AbstractValidator<GetGroupPaymentsQuery>
    {
        public GetGroupPaymentsQueryValidator()
        {
            RuleFor(x => x.GroupId).NotEmpty().WithMessage("معرّف الجروب مطلوب.");

            RuleFor(x => x.PageNumber)
                .GreaterThanOrEqualTo(1).WithMessage("رقم الصفحة يجب أن يكون 1 على الأقل.");

            RuleFor(x => x.PageSize)
                .GreaterThanOrEqualTo(1).WithMessage("حجم الصفحة يجب أن يكون 1 على الأقل.")
                .LessThanOrEqualTo(PaginationDefaults.MaxPageSize)
                .WithMessage($"حجم الصفحة يجب ألا يتجاوز {PaginationDefaults.MaxPageSize}.");

            RuleFor(x => x)
                .Must(x => x.From is null || x.To is null || x.From <= x.To)
                .WithMessage("تاريخ البداية يجب ألا يكون بعد تاريخ النهاية.");
        }
    }

    public class GetGroupPaymentsQueryHandler
        : IRequestHandler<GetGroupPaymentsQuery, PaginatedResponse<PaymentResponse>>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetGroupPaymentsQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<PaginatedResponse<PaymentResponse>> Handle(
            GetGroupPaymentsQuery request,
            CancellationToken cancellationToken)
        {
            await GroupAuthorizationGuard.EnsureCanViewAsync(
                _unitOfWork, _currentUser, request.GroupId, cancellationToken);

            var query = _unitOfWork.Repository<Domain.Entities.Payment>()
                .Query().AsNoTracking()
                .Where(p => p.GroupId == request.GroupId);

            if (request.MemberId is not null)
            {
                query = query.Where(p => p.GroupMemberId == request.MemberId.Value);
            }

            if (request.PaymentMethod is not null)
            {
                query = query.Where(p => p.PaymentMethod == request.PaymentMethod.Value);
            }

            if (request.IsReversed is not null)
            {
                query = query.Where(p => p.IsReversed == request.IsReversed.Value);
            }

            if (request.From is not null)
            {
                query = query.Where(p => p.PaymentDate >= request.From.Value);
            }

            if (request.To is not null)
            {
                query = query.Where(p => p.PaymentDate <= request.To.Value);
            }

            var totalCount = await query.CountAsync(cancellationToken);

            var pageSize = Math.Min(request.PageSize, PaginationDefaults.MaxPageSize);
            var pageNumber = Math.Max(request.PageNumber, 1);

            var payments = await query
                .OrderByDescending(p => p.PaymentDate)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Include(p => p.GroupMember)
                    .ThenInclude(m => m.User)
                .Include(p => p.RecordedByUser)
                .Include(p => p.PaymentAllocations)
                    .ThenInclude(a => a.Installment)
                        .ThenInclude(i => i.GroupCycle)
                .ToListAsync(cancellationToken);

            var items = payments
                .Select(Common.PaymentMappingExtensions.ToResponse)
                .ToList();

            return PaginatedResponse<PaymentResponse>.Create(
                items,
                pageNumber,
                pageSize,
                totalCount);
        }
    }
}
