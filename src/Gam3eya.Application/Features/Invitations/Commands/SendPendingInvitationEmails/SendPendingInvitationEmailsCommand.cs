using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Domain.Entities;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Gam3eya.Application.Features.Invitations.Commands.SendPendingInvitationEmails;

/// <summary>
/// System-triggered sweep (no validator / authorization guard - same shape as
/// SendPendingExternalMessagesCommand). Sends the invitation email for every
/// Pending <see cref="InvitationEmailOutbox"/> row, bounded to one batch per
/// sweep so a 200-invitee import drains over a few ticks instead of one long
/// SMTP burst.
///
/// An invitation that is no longer Pending/unexpired by the time its row is
/// reached (accepted, declined, revoked, expired) is marked Sent-as-skipped
/// rather than mailed - a dead link is worse than no email.
/// </summary>
public record SendPendingInvitationEmailsCommand : IRequest<int>;

public class SendPendingInvitationEmailsCommandHandler
    : IRequestHandler<SendPendingInvitationEmailsCommand, int>
{
    private const int MaxAttempts = 5;
    private const int BatchSize = 25;

    private readonly IUnitOfWork _unitOfWork;
    private readonly IEmailService _emailService;
    private readonly ILogger<SendPendingInvitationEmailsCommandHandler> _logger;

    public SendPendingInvitationEmailsCommandHandler(
        IUnitOfWork unitOfWork,
        IEmailService emailService,
        ILogger<SendPendingInvitationEmailsCommandHandler> logger)
    {
        _unitOfWork = unitOfWork;
        _emailService = emailService;
        _logger = logger;
    }

    public async Task<int> Handle(SendPendingInvitationEmailsCommand request, CancellationToken cancellationToken)
    {
        var repo = _unitOfWork.Repository<InvitationEmailOutbox>();

        var pending = await repo.Query()
            .Include(o => o.Invitation).ThenInclude(i => i.InvitedUser)
            .Include(o => o.Invitation).ThenInclude(i => i.Group)
            .Where(o => o.Status == ExternalMessageStatus.Pending)
            .OrderBy(o => o.CreatedAt)
            .Take(BatchSize)
            .ToListAsync(cancellationToken);

        var sent = 0;

        foreach (var row in pending)
        {
            var invitation = row.Invitation;
            var email = invitation.InvitedUser?.Email;

            // Nothing useful to send: mark done so it is not retried forever.
            if (invitation.Status != InvitationStatus.Pending
                || invitation.ExpiresAt <= DateTime.UtcNow
                || string.IsNullOrWhiteSpace(email))
            {
                row.Status = ExternalMessageStatus.Sent;
                row.LastError = "skipped: invitation no longer pending, expired, or user has no email";
                repo.Update(row);
                continue;
            }

            row.AttemptCount++;

            try
            {
                await _emailService.SendGroupInvitationAsync(
                    email,
                    invitation.InvitedUser!.FirstName,
                    invitation.Group.Name,
                    invitation.Token,
                    cancellationToken);

                row.Status = ExternalMessageStatus.Sent;
                row.SentAt = DateTime.UtcNow;
                row.LastError = null;
                sent++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                row.LastError = ex.Message.Length > 500 ? ex.Message[..500] : ex.Message;

                if (row.AttemptCount >= MaxAttempts)
                {
                    row.Status = ExternalMessageStatus.Failed;
                    _logger.LogWarning(ex,
                        "[Invitations] Giving up emailing invitation {InvitationId} after {Attempts} attempts.",
                        invitation.Id, row.AttemptCount);
                }
                // else: stays Pending and is retried on a later sweep.
            }

            repo.Update(row);
        }

        if (pending.Count > 0)
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return sent;
    }
}
