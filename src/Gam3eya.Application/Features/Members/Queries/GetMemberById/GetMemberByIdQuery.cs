using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Members.Common;
using Gam3eya.Application.Features.Members.Dtos;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Members.Queries.GetMemberById
{
    public record GetMemberByIdQuery(Guid GroupId, Guid MemberId) : IRequest<GroupMemberResponse>;

    public class GetMemberByIdQueryHandler : IRequestHandler<GetMemberByIdQuery, GroupMemberResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetMemberByIdQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<GroupMemberResponse> Handle(
            GetMemberByIdQuery request,
            CancellationToken cancellationToken)
        {
            await GroupAuthorizationGuard.EnsureCanViewAsync(
                _unitOfWork, _currentUser, request.GroupId, cancellationToken);

            var member = await MemberLookupGuard.GetScopedMemberAsync(
                _unitOfWork, request.GroupId, request.MemberId, cancellationToken);

            member.User ??= await _unitOfWork.Repository<Domain.Entities.ApplicationUser>()
                .Query()
                .AsNoTracking()
                .SingleAsync(u => u.Id == member.UserId, cancellationToken);

            return member.ToResponse();
        }
    }
}
