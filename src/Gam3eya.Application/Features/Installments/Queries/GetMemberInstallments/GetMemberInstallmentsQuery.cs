using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Installments.Dtos;
using Gam3eya.Contracts.Constants;
using Gam3eya.Contracts.Responses;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Installments.Queries.GetMemberInstallments
{
    public record GetMemberInstallmentsQuery(
        Guid MemberId,
        int PageNumber,
        int PageSize,
        InstallmentStatus? Status) : IRequest<PaginatedResponse<InstallmentResponse>>;

    public class GetMemberInstallmentsQueryValidator : AbstractValidator<GetMemberInstallmentsQuery>
    {
        public GetMemberInstallmentsQueryValidator()
        {
            RuleFor(x => x.MemberId).NotEmpty().WithMessage("معرّف العضو مطلوب.");

            RuleFor(x => x.PageNumber)
                .GreaterThanOrEqualTo(1).WithMessage("رقم الصفحة يجب أن يكون 1 على الأقل.");

            RuleFor(x => x.PageSize)
                .GreaterThanOrEqualTo(1).WithMessage("حجم الصفحة يجب أن يكون 1 على الأقل.")
                .LessThanOrEqualTo(PaginationDefaults.MaxPageSize)
                .WithMessage($"حجم الصفحة يجب ألا يتجاوز {PaginationDefaults.MaxPageSize}.");
        }
    }

    public class GetMemberInstallmentsQueryHandler
        : IRequestHandler<GetMemberInstallmentsQuery, PaginatedResponse<InstallmentResponse>>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetMemberInstallmentsQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<PaginatedResponse<InstallmentResponse>> Handle(
            GetMemberInstallmentsQuery request,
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

            var query = _unitOfWork.Repository<Domain.Entities.Installment>()
                .Query()
                .Where(i => i.GroupMemberId == request.MemberId);

            if (request.Status is not null)
            {
                query = query.Where(i => i.Status == request.Status);
            }

            var totalCount = await query.CountAsync(cancellationToken);

            var pageSize = Math.Min(request.PageSize, PaginationDefaults.MaxPageSize);
            var pageNumber = Math.Max(request.PageNumber, 1);

            var installments = await query
                .OrderBy(i => i.DueDate)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Include(i => i.GroupCycle)
                .ToListAsync(cancellationToken);

            foreach (var installment in installments)
            {
                installment.GroupMember = member;
            }

            var items = installments
                .Select(Common.InstallmentMappingExtensions.ToResponse)
                .ToList();

            return PaginatedResponse<InstallmentResponse>.Create(
                items,
                pageNumber,
                pageSize,
                totalCount);
        }
    }
}
