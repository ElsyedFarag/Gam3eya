using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Users.Dtos;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Users.Queries.GetUserTrustScore
{
    public record GetUserTrustScoreQuery(Guid UserId) : IRequest<TrustScoreResponse>;

    /// <summary>
    /// Aggregates a user's payment reliability across every group they've
    /// ever been a member of - not scoped to one group, unlike the rest of
    /// the Reports feature - because the entire point is to answer "should
    /// I let this person into MY group" using their track record elsewhere.
    ///
    /// The single heaviest-weighted signal is
    /// <see cref="TrustScoreResponse.PostPayoutDefaultCount"/>: a member
    /// who received their payout and then stopped paying afterward is the
    /// core fraud risk a ROSCA exists to guard against, so that counts for
    /// far more than an isolated late payment.
    ///
    /// Deliberately computed on demand rather than stored/denormalized -
    /// it's a handful of indexed queries over a bounded per-user dataset,
    /// and computing fresh means it's never stale and needs no background
    /// job or cache-invalidation logic to keep in sync with every payment/
    /// installment event elsewhere in the system.
    /// </summary>
    public class GetUserTrustScoreQueryHandler : IRequestHandler<GetUserTrustScoreQuery, TrustScoreResponse>
    {
        // Tunable scoring weights - documented here since nothing forces a
        // particular formula; these are a reasonable starting point, not a
        // regulated calculation.
        private const decimal PunctualityWeight = 50m;
        private const int OverdueMaxPenalty = 30;
        private const int OverduePenaltyPerItem = 5;
        private const int ReversalMaxPenalty = 10;
        private const int ReversalPenaltyPerItem = 2;
        private const int PostPayoutDefaultPenaltyPerItem = 25;

        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GetUserTrustScoreQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<TrustScoreResponse> Handle(
            GetUserTrustScoreQuery request,
            CancellationToken cancellationToken)
        {
            var targetUserExists = await _unitOfWork.Repository<Domain.Entities.ApplicationUser>()
                .Query().AsNoTracking()
                .AnyAsync(u => u.Id == request.UserId, cancellationToken);

            if (!targetUserExists)
            {
                throw new NotFoundException("User", request.UserId);
            }

            await EnsureCanViewAsync(request.UserId, cancellationToken);

            var memberships = await _unitOfWork.Repository<Domain.Entities.GroupMember>()
                .Query().AsNoTracking()
                .Where(m => m.UserId == request.UserId)
                .Select(m => new { m.Id, m.Status, GroupStatus = m.Group.Status })
                .ToListAsync(cancellationToken);

            var memberIds = memberships.Select(m => m.Id).ToList();

            var totalGroupsJoined = memberships.Count;
            var completedGroupsCount = memberships.Count(m => m.GroupStatus == Status.Completed);
            var withdrawnGroupsCount = memberships.Count(m => m.Status == GroupMemberStatus.Withdrawn);

            if (memberIds.Count == 0)
            {
                return BuildNoHistoryResponse(request.UserId);
            }

            var utcNow = DateTime.UtcNow;

            var installments = await _unitOfWork.Repository<Domain.Entities.Installment>()
                .Query().AsNoTracking()
                .Where(i => memberIds.Contains(i.GroupMemberId) && i.Status != InstallmentStatus.Cancelled)
                .Select(i => new { i.GroupMemberId, i.Status, i.DueDate, i.PaidAt })
                .ToListAsync(cancellationToken);

            // Only installments whose due date has actually arrived count
            // toward punctuality - one not yet due can't be "late" or "on
            // time" yet.
            var dueInstallments = installments.Where(i => i.DueDate <= utcNow).ToList();

            var paidOnTimeCount = dueInstallments.Count(i => i.PaidAt.HasValue && i.PaidAt <= i.DueDate);
            var paidLateCount = dueInstallments.Count(i => i.PaidAt.HasValue && i.PaidAt > i.DueDate);
            var overdueCount = dueInstallments.Count(i => i.Status == InstallmentStatus.Overdue);
            var totalInstallmentsDue = dueInstallments.Count;

            var reversedPaymentsCount = await _unitOfWork.Repository<Domain.Entities.Payment>()
                .Query().AsNoTracking()
                .CountAsync(p => memberIds.Contains(p.GroupMemberId) && p.IsReversed, cancellationToken);

            var paidPayouts = await _unitOfWork.Repository<Domain.Entities.Payout>()
                .Query().AsNoTracking()
                .Where(p => memberIds.Contains(p.BeneficiaryMemberId) && p.Status == PayoutStatus.Paid)
                .Select(p => new { p.BeneficiaryMemberId, p.PayoutDate })
                .ToListAsync(cancellationToken);

            var postPayoutDefaultCount = paidPayouts.Count(payout =>
                installments.Any(i =>
                    i.GroupMemberId == payout.BeneficiaryMemberId
                    && i.DueDate > payout.PayoutDate
                    && i.Status == InstallmentStatus.Overdue));

            var onTimeRate = totalInstallmentsDue > 0
                ? (paidOnTimeCount + (paidLateCount * 0.5m)) / totalInstallmentsDue
                : 1m; // no due installments yet - neither penalized nor rewarded on this axis

            var score = 100m;
            score -= (1 - onTimeRate) * PunctualityWeight;
            score -= Math.Min(overdueCount * OverduePenaltyPerItem, OverdueMaxPenalty);
            score -= Math.Min(reversedPaymentsCount * ReversalPenaltyPerItem, ReversalMaxPenalty);
            score -= postPayoutDefaultCount * PostPayoutDefaultPenaltyPerItem;

            var clampedScore = (int)Math.Round(Math.Clamp(score, 0m, 100m));

            // A member with no installment yet due (e.g. just joined a
            // group whose first payment cycle hasn't started) has nothing
            // meaningful to score on punctuality - report NoHistory rather
            // than a misleadingly perfect 100.
            var hasSufficientHistory = totalInstallmentsDue > 0 || postPayoutDefaultCount > 0;

            var tier = !hasSufficientHistory
                ? TrustTier.NoHistory
                : clampedScore switch
                {
                    >= 85 => TrustTier.Excellent,
                    >= 65 => TrustTier.Good,
                    >= 40 => TrustTier.Fair,
                    _ => TrustTier.Poor,
                };

            return new TrustScoreResponse(
                request.UserId,
                hasSufficientHistory,
                hasSufficientHistory ? clampedScore : 0,
                tier,
                totalGroupsJoined,
                completedGroupsCount,
                withdrawnGroupsCount,
                totalInstallmentsDue,
                paidOnTimeCount,
                paidLateCount,
                overdueCount,
                Math.Round(onTimeRate * 100m, 1),
                reversedPaymentsCount,
                postPayoutDefaultCount,
                BuildSummary(hasSufficientHistory, tier, postPayoutDefaultCount, overdueCount));
        }

        private static TrustScoreResponse BuildNoHistoryResponse(Guid userId)
            => new(
                userId,
                HasSufficientHistory: false,
                Score: 0,
                Tier: TrustTier.NoHistory,
                TotalGroupsJoined: 0,
                CompletedGroupsCount: 0,
                WithdrawnGroupsCount: 0,
                TotalInstallmentsDue: 0,
                PaidOnTimeCount: 0,
                PaidLateCount: 0,
                CurrentlyOverdueCount: 0,
                OnTimePaymentRatePercentage: 0,
                ReversedPaymentsCount: 0,
                PostPayoutDefaultCount: 0,
                Summary: "لا يوجد سجل جمعيات سابق لهذا المستخدم بعد.");

        private static string BuildSummary(bool hasHistory, TrustTier tier, int postPayoutDefaults, int overdueCount)
        {
            if (!hasHistory)
            {
                return "لا يوجد سجل مدفوعات كافٍ بعد لتقييم هذا المستخدم.";
            }

            if (postPayoutDefaults > 0)
            {
                return $"تحذير: توقف هذا المستخدم عن السداد بعد استلام مستحقاته في {postPayoutDefaults} جمعية/جمعيات سابقة.";
            }

            return tier switch
            {
                TrustTier.Excellent => "سجل ممتاز - التزام كامل بالمواعيد.",
                TrustTier.Good => "سجل جيد بشكل عام.",
                TrustTier.Fair => overdueCount > 0
                    ? $"يوجد {overdueCount} قسط متأخر حاليًا - يُنصح بالمتابعة."
                    : "سجل متوسط.",
                _ => "سجل ضعيف - يُنصح بالحذر والمتابعة الدقيقة.",
            };
        }

        /// <summary>
        /// A financial reliability history is sensitive - visible to the
        /// user themselves, any global admin, or an Owner/Manager of a
        /// group the target user is (or is pending an invitation to
        /// become) a member of, i.e. someone with an actual, legitimate
        /// reason to be vetting them.
        /// </summary>
        private async Task EnsureCanViewAsync(Guid targetUserId, CancellationToken cancellationToken)
        {
            if (GroupAuthorizationGuard.IsGlobalAdmin(_currentUser))
            {
                return;
            }

            var callerId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            if (callerId == targetUserId)
            {
                return;
            }

            var targetGroupIds = await _unitOfWork.Repository<Domain.Entities.GroupMember>()
                .Query().AsNoTracking()
                .Where(m => m.UserId == targetUserId)
                .Select(m => m.GroupId)
                .ToListAsync(cancellationToken);

            var targetInvitedGroupIds = await _unitOfWork.Repository<Domain.Entities.Invitation>()
                .Query().AsNoTracking()
                .Where(i => i.InvitedUserId == targetUserId && i.Status == InvitationStatus.Pending)
                .Select(i => i.GroupId)
                .ToListAsync(cancellationToken);

            var relevantGroupIds = targetGroupIds.Concat(targetInvitedGroupIds).Distinct().ToList();

            var callerIsOwnerOrManagerOfRelevantGroup = relevantGroupIds.Count > 0
                && await _unitOfWork.Repository<Domain.Entities.GroupMember>()
                    .Query().AsNoTracking()
                    .AnyAsync(m => relevantGroupIds.Contains(m.GroupId)
                                   && m.UserId == callerId
                                   && m.Status == GroupMemberStatus.Active
                                   && (m.Role == GroupMemberRole.Owner || m.Role == GroupMemberRole.Manager),
                        cancellationToken);

            if (!callerIsOwnerOrManagerOfRelevantGroup)
            {
                throw new ForbiddenException("ليس لديك صلاحية لعرض تقييم الثقة الخاص بهذا المستخدم.");
            }
        }
    }
}
