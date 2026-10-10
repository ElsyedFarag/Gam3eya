using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Payments.Dtos;
using Gam3eya.Contracts.Constants;
using Gam3eya.Contracts.Responses;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Payments.Queries.GetMemberPayments
{
    public record GetMemberPaymentsQuery(
        Guid MemberId,
        int PageNumber,
        int PageSize,
        PaymentMethod? PaymentMethod,
        bool? IsReversed,
        DateTime? From,
        DateTime? To) : IRequest<PaginatedResponse<PaymentResponse>>;

    public class GetMemberPaymentsQueryValidator : AbstractValidator<GetMemberPaymentsQuery>
    {
        public GetMemberPaymentsQueryValidator()
        {
            RuleFor(x => x.MemberId).NotEmpty().WithMessage("معرّف العضو مطلوب.");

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

    public class GetMemberPaymentsQueryHandler
        : IRequestHandler<GetMemberPaymentsQuery, PaginatedResponse<PaymentResponse>>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetMemberPaymentsQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<PaginatedResponse<PaymentResponse>> Handle(
            GetMemberPaymentsQuery request,
            CancellationToken cancellationToken)
        {
            // The route only carries {memberId}, so the member's own group
            // has to be resolved before we know which group to authorize
            // the caller against.
            var member = await _unitOfWork.Repository<Domain.Entities.GroupMember>()
                .Query()
                .Include(m => m.User)
                .AsNoTracking()
                .SingleOrDefaultAsync(m => m.Id == request.MemberId, cancellationToken);

            if (member is null)
            {
                throw new NotFoundException("GroupMember", request.MemberId);
            }

            await GroupAuthorizationGuard.EnsureCanViewAsync(
                _unitOfWork, _currentUser, member.GroupId, cancellationToken);

            var query = _unitOfWork.Repository<Domain.Entities.Payment>()
                .Query()
                .Where(p => p.GroupMemberId == request.MemberId);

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
                .Include(p => p.RecordedByUser)
                .Include(p => p.PaymentAllocations)
                    .ThenInclude(a => a.Installment)
                        .ThenInclude(i => i.GroupCycle)
                .ToListAsync(cancellationToken);

            foreach (var payment in payments)
            {
                payment.GroupMember = member;
            }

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
