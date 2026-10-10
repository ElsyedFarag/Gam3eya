using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Users.Dtos;
using Gam3eya.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Users.Queries.GetMyDataExport
{
    /// <summary>
    /// Data-portability counterpart to RequestAccountDeletionCommand -
    /// everything this app holds that's specifically about the calling
    /// user, in one JSON document they can download and keep. Five
    /// independent queries (one per data category) rather than one
    /// giant joined query, since each category has an unrelated shape
    /// and there's no single natural join key across all of them.
    /// </summary>
    public record GetMyDataExportQuery : IRequest<MyDataExportResponse>;

    public class GetMyDataExportQueryHandler : IRequestHandler<GetMyDataExportQuery, MyDataExportResponse>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly UserManager<ApplicationUser> _userManager;

        public GetMyDataExportQueryHandler(
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            UserManager<ApplicationUser> userManager)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _userManager = userManager;
        }

        public async Task<MyDataExportResponse> Handle(
            GetMyDataExportQuery request,
            CancellationToken cancellationToken)
        {
            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var user = await _userManager.FindByIdAsync(userId.ToString())
                ?? throw new NotFoundException("User", userId);

            var profile = new MyDataExportProfile(
                user.Id,
                user.FirstName,
                user.LastName,
                user.Email ?? string.Empty,
                user.PhoneNumber,
                user.CreatedAt,
                user.LastLoginAt);

            var memberships = await _unitOfWork.Repository<GroupMember>()
                .Query().AsNoTracking()
                .Where(m => m.UserId == userId)
                .Select(m => new MyDataExportMembership(
                    m.Group.Name,
                    m.Role.ToString(),
                    m.Status.ToString(),
                    m.JoinDate,
                    m.ContributionAmount))
                .ToListAsync(cancellationToken);

            var payments = await _unitOfWork.Repository<Payment>()
                .Query().AsNoTracking()
                .Where(p => p.GroupMember.UserId == userId)
                .Select(p => new MyDataExportPayment(
                    p.Group.Name,
                    p.Amount,
                    p.PaymentDate,
                    p.PaymentMethod.ToString(),
                    p.ReferenceNumber,
                    p.IsReversed))
                .ToListAsync(cancellationToken);

            var installments = await _unitOfWork.Repository<Installment>()
                .Query().AsNoTracking()
                .Where(i => i.GroupMember.UserId == userId)
                .Select(i => new MyDataExportInstallment(
                    i.Group.Name,
                    i.Amount,
                    i.PaidAmount,
                    i.Status.ToString(),
                    i.DueDate,
                    i.PaidAt))
                .ToListAsync(cancellationToken);

            var payouts = await _unitOfWork.Repository<Payout>()
                .Query().AsNoTracking()
                .Where(p => p.BeneficiaryMember.UserId == userId)
                .Select(p => new MyDataExportPayout(
                    p.Group.Name,
                    p.Amount,
                    p.PayoutDate,
                    p.Status.ToString(),
                    p.PaymentMethod.ToString()))
                .ToListAsync(cancellationToken);

            var notifications = await _unitOfWork.Repository<Notification>()
                .Query().AsNoTracking()
                .Where(n => n.UserId == userId)
                .OrderByDescending(n => n.CreatedAt)
                .Select(n => new MyDataExportNotification(n.Title, n.Message, n.CreatedAt, n.IsRead))
                .ToListAsync(cancellationToken);

            return new MyDataExportResponse(
                DateTime.UtcNow,
                profile,
                memberships,
                payments,
                installments,
                payouts,
                notifications);
        }
    }
}
