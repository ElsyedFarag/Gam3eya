using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Common.Monitoring;
using Gam3eya.Application.Features.Admin.Common;
using Gam3eya.Contracts.Constants;
using Gam3eya.Domain.Entities;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Gam3eya.Application.Features.Monitoring.Commands;

/// <summary>
/// Emits one Error through the SAME path a real background-job alert takes, so a SuperAdmin can
/// prove "Sentry receives it and the alert rule emails me" without waiting for a real outage.
/// It touches no data besides one audit row.
/// </summary>
public record SendTestAlertCommand : IRequest;

public class SendTestAlertCommandHandler : IRequestHandler<SendTestAlertCommand>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<SendTestAlertCommandHandler> _logger;

    public SendTestAlertCommandHandler(
        ICurrentUserService currentUser,
        IUnitOfWork unitOfWork,
        ILogger<SendTestAlertCommandHandler> logger)
    {
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task Handle(SendTestAlertCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.HasPermission(Permissions.MonitoringManage))
        {
            throw new UnauthorizedAccessException("Sending a test alert is restricted to the SuperAdmin.");
        }

        // Error level on purpose: only Error+ reaches Sentry (see Program.cs).
        _logger.LogError(
            BackgroundJobAlerts.Marker + "Test][TestAlert] Manual test alert from the admin API - safe to ignore. Time {Time:o}",
            DateTime.UtcNow);

        await AdminAuditLogger.LogAsync(
            _unitOfWork, _currentUser,
            action: "MonitoringTestAlert",
            entityName: nameof(ApplicationUser),
            entityId: _currentUser.UserId!.Value,
            oldValues: null,
            newValues: null,
            cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
