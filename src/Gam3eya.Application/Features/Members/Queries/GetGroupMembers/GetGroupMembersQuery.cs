using FluentValidation;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Members.Dtos;
using Gam3eya.Contracts.Constants;
using Gam3eya.Contracts.Responses;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Members.Queries.GetGroupMembers
{
    public record GetGroupMembersQuery(
        Guid GroupId,
        int PageNumber,
        int PageSize,
        string? Search,
        GroupMemberStatus? Status,
        GroupMemberRole? Role) : IRequest<PaginatedResponse<GroupMemberResponse>>;

    public class GetGroupMembersQueryValidator : AbstractValidator<GetGroupMembersQuery>
    {
        public GetGroupMembersQueryValidator()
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

    public class GetGroupMembersQueryHandler
        : IRequestHandler<GetGroupMembersQuery, PaginatedResponse<GroupMemberResponse>>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetGroupMembersQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<PaginatedResponse<GroupMemberResponse>> Handle(
            GetGroupMembersQuery request,
            CancellationToken cancellationToken)
        {
            await GroupAuthorizationGuard.EnsureCanViewAsync(
                _unitOfWork, _currentUser, request.GroupId, cancellationToken);

            var query = _unitOfWork.Repository<Domain.Entities.GroupMember>()
                .Query().AsNoTracking()
                .Where(m => m.GroupId == request.GroupId);

            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                var search = request.Search.Trim();
                query = query.Where(m =>
                    EF.Functions.Like(m.User.FirstName, $"%{search}%") ||
                    EF.Functions.Like(m.User.LastName, $"%{search}%"));
            }

            if (request.Status is not null)
            {
                query = query.Where(m => m.Status == request.Status);
            }

            if (request.Role is not null)
            {
                query = query.Where(m => m.Role == request.Role);
            }

            var totalCount = await query.CountAsync(cancellationToken);

            var pageSize = Math.Min(request.PageSize, PaginationDefaults.MaxPageSize);
            var pageNumber = Math.Max(request.PageNumber, 1);

            var members = await query
                .OrderBy(m => m.CollectionOrder)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Include(m => m.User)
                .ToListAsync(cancellationToken);

            var items = members
                .Select(Common.MemberMappingExtensions.ToResponse)
                .ToList();

            return PaginatedResponse<GroupMemberResponse>.Create(
                items,
                pageNumber,
                pageSize,
                totalCount);
        }
    }
}
