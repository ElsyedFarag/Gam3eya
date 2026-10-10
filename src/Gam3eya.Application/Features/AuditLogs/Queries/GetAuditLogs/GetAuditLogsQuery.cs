using FluentValidation;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.AuditLogs.Dtos;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Contracts.Constants;
using Gam3eya.Contracts.Responses;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.AuditLogs.Queries.GetAuditLogs
{
    public record GetAuditLogsQuery(
        int PageNumber,
        int PageSize,
        string? EntityName,
        Guid? EntityId,
        Guid? UserId,
        string? Action,
        DateTime? From,
        DateTime? To) : IRequest<PaginatedResponse<AuditLogResponse>>;

    public class GetAuditLogsQueryValidator : AbstractValidator<GetAuditLogsQuery>
    {
        public GetAuditLogsQueryValidator()
        {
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

    /// <summary>
    /// AuditLog is written to for every sensitive financial operation but
    /// has no Create/Update/Delete endpoint of its own - regular users
    /// can never touch it directly. Reading it back is restricted to
    /// global admins (SuperAdmin/Admin) only; it's an oversight tool, not
    /// group-scoped data any member should see.
    /// </summary>
    public class GetAuditLogsQueryHandler : IRequestHandler<GetAuditLogsQuery, PaginatedResponse<AuditLogResponse>>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetAuditLogsQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<PaginatedResponse<AuditLogResponse>> Handle(
            GetAuditLogsQuery request,
            CancellationToken cancellationToken)
        {
            if (!_currentUser.HasPermission(Permissions.AuditView))
            {
                throw new UnauthorizedAccessException("AuditLogs are restricted to administrators.");
            }

            var query = _unitOfWork.Repository<Domain.Entities.AuditLog>().Query().AsNoTracking();

            query = AuditLogFilters.Apply(
                query,
                request.EntityName,
                request.EntityId,
                request.UserId,
                request.Action,
                request.From,
                request.To);

            var totalCount = await query.CountAsync(cancellationToken);

            var pageSize = Math.Min(request.PageSize, PaginationDefaults.MaxPageSize);
            var pageNumber = Math.Max(request.PageNumber, 1);

            var items = await query
                .OrderByDescending(a => a.CreatedAt)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Select(a => new AuditLogResponse(
                    a.Id,
                    a.UserId,
                    a.ApplicationUser == null
                        ? null
                        : (a.ApplicationUser.FirstName + " " + a.ApplicationUser.LastName).Trim(),
                    a.Action,
                    a.EntityName,
                    a.EntityId,
                    a.OldValues,
                    a.NewValues,
                    a.IpAddress,
                    a.UserAgent,
                    a.CreatedAt))
                .ToListAsync(cancellationToken);

            return PaginatedResponse<AuditLogResponse>.Create(items, pageNumber, pageSize, totalCount);
        }
    }
}
