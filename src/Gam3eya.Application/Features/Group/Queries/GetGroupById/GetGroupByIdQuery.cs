using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Group.Dtos;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Group.Queries.GetGroupById
{
    public record GetGroupByIdQuery(Guid Id) : IRequest<GroupResponse>;

    public class GetGroupByIdQueryHandler : IRequestHandler<GetGroupByIdQuery, GroupResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetGroupByIdQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<GroupResponse> Handle(
            GetGroupByIdQuery request,
            CancellationToken cancellationToken)
        {
            var group = await _unitOfWork.Repository<Domain.Entities.Group>()
                .Query().AsNoTracking()
                .Where(g => g.Id == request.Id)
                .Select(g => new
                {
                    Group = g,
                    ActiveMembersCount = g.Members.Count(m => m.Status == GroupMemberStatus.Active)
                })
                .SingleOrDefaultAsync(cancellationToken)
                ?? throw new NotFoundException("Group", request.Id);

            await GroupAuthorizationGuard.EnsureCanViewAsync(
                _unitOfWork, _currentUser, request.Id, cancellationToken);

            var currentUserRole = await GetCurrentUserRoleAsync(request.Id, cancellationToken);

            return new GroupResponse(
                group.Group.Id,
                group.Group.Name,
                group.Group.Description,
                group.Group.ContributionAmount,
                group.Group.Frequency.ToString(),
                group.Group.StartDate,
                group.Group.EndDate,
                group.Group.Currency.ToString(),
                group.Group.Status.ToString(),
                group.ActiveMembersCount,
                group.Group.CreatedAt,
                group.Group.CreatedBy,
                group.Group.UpdatedAt,
                currentUserRole);
        }

        /// <summary>
        /// Null for a global admin with no actual membership row - the
        /// frontend treats that the same as "no in-group role" and falls
        /// back to the global-admin flag it already has for gating.
        /// </summary>
        private async Task<string?> GetCurrentUserRoleAsync(Guid groupId, CancellationToken cancellationToken)
        {
            if (_currentUser.UserId is not { } userId)
            {
                return null;
            }

            var role = await _unitOfWork.Repository<Domain.Entities.GroupMember>()
                .Query().AsNoTracking()
                .Where(m => m.GroupId == groupId
                            && m.UserId == userId
                            && m.Status == GroupMemberStatus.Active)
                .Select(m => (GroupMemberRole?)m.Role)
                .FirstOrDefaultAsync(cancellationToken);

            return role?.ToString();
        }
    }
}
