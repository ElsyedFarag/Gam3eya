using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Contracts.Constants;
using Gam3eya.Application.Features.Group.Common;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.AuditLogs.Queries.GetAuditLogFilterOptions;

/// <summary>
/// The distinct entity names and actions that actually exist in the log, so
/// the admin UI can offer dropdowns instead of making admins guess exact
/// (case-sensitive) strings.
/// </summary>
public record GetAuditLogFilterOptionsQuery : IRequest<AuditLogFilterOptions>;

public record AuditLogFilterOptions(
    IReadOnlyList<string> EntityNames,
    IReadOnlyList<string> Actions);

public class GetAuditLogFilterOptionsQueryHandler
    : IRequestHandler<GetAuditLogFilterOptionsQuery, AuditLogFilterOptions>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;

    public GetAuditLogFilterOptionsQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
    {
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<AuditLogFilterOptions> Handle(
        GetAuditLogFilterOptionsQuery request,
        CancellationToken cancellationToken)
    {
        if (!_currentUser.HasPermission(Permissions.AuditView))
        {
            throw new UnauthorizedAccessException("AuditLogs are restricted to administrators.");
        }

        var logs = _unitOfWork.Repository<Domain.Entities.AuditLog>().Query().AsNoTracking();

        var entityNames = await logs.Select(a => a.EntityName).Distinct().OrderBy(x => x)
            .ToListAsync(cancellationToken);
        var actions = await logs.Select(a => a.Action).Distinct().OrderBy(x => x)
            .ToListAsync(cancellationToken);

        return new AuditLogFilterOptions(entityNames, actions);
    }
}
