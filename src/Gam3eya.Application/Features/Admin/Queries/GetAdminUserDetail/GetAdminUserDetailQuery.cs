using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Contracts.Constants;
using Gam3eya.Application.Features.Admin.Dtos;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Admin.Queries.GetAdminUserDetail
{
    public record GetAdminUserDetailQuery(Guid UserId) : IRequest<AdminUserDetailResponse>;

    public class GetAdminUserDetailQueryHandler
        : IRequestHandler<GetAdminUserDetailQuery, AdminUserDetailResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly UserManager<ApplicationUser> _userManager;

        public GetAdminUserDetailQueryHandler(
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            UserManager<ApplicationUser> userManager)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _userManager = userManager;
        }

        public async Task<AdminUserDetailResponse> Handle(
            GetAdminUserDetailQuery request,
            CancellationToken cancellationToken)
        {
            if (!_currentUser.HasPermission(Permissions.UsersView))
            {
                throw new UnauthorizedAccessException("Admin user details are restricted to administrators.");
            }

            var user = await _unitOfWork.Repository<ApplicationUser>()
                .GetByIdAsync(request.UserId, cancellationToken)
                ?? throw new NotFoundException("User", request.UserId);

            var roles = await _userManager.GetRolesAsync(user);

            var memberships = await _unitOfWork.Repository<GroupMember>()
                .Query().AsNoTracking()
                .Where(m => m.UserId == request.UserId)
                .Select(m => new AdminUserGroupMembership(
                    m.GroupId,
                    m.Group.Name,
                    m.Role.ToString(),
                    m.Status.ToString()))
                .ToListAsync(cancellationToken);

            return new AdminUserDetailResponse(
                user.Id,
                $"{user.FirstName} {user.LastName}".Trim(),
                user.Email ?? string.Empty,
                user.PhoneNumber,
                user.EmailConfirmed,
                user.PhoneNumberConfirmed,
                user.TwoFactorEnabled,
                user.IsActive,
                roles.ToList(),
                user.CreatedAt,
                user.LastLoginAt,
                memberships);
        }
    }
}
