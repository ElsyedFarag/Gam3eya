using FluentValidation;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Installments.Dtos;
using Gam3eya.Contracts.Constants;
using Gam3eya.Contracts.Responses;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Installments.Queries.GetGroupInstallments
{
    public record GetGroupInstallmentsQuery(
        Guid GroupId,
        int PageNumber,
        int PageSize,
        InstallmentStatus? Status) : IRequest<PaginatedResponse<InstallmentResponse>>;

    public class GetGroupInstallmentsQueryValidator : AbstractValidator<GetGroupInstallmentsQuery>
    {
        public GetGroupInstallmentsQueryValidator()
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

    public class GetGroupInstallmentsQueryHandler
        : IRequestHandler<GetGroupInstallmentsQuery, PaginatedResponse<InstallmentResponse>>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetGroupInstallmentsQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<PaginatedResponse<InstallmentResponse>> Handle(
            GetGroupInstallmentsQuery request,
            CancellationToken cancellationToken)
        {
            await GroupAuthorizationGuard.EnsureCanViewAsync(
                _unitOfWork, _currentUser, request.GroupId, cancellationToken);

            var query = _unitOfWork.Repository<Domain.Entities.Installment>()
                .Query().AsNoTracking()
                .Where(i => i.GroupId == request.GroupId);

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
                .Include(i => i.GroupMember)
                    .ThenInclude(m => m.User)
                .ToListAsync(cancellationToken);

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
