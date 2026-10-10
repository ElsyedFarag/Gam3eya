using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Cycles.Dtos;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Notifications.Common;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Cycles.Commands.GenerateGroupCycles
{
    /// <summary>
    /// The Business Operation the requirements call out explicitly (§4.5):
    /// generating a Group's Cycles is NOT plain CRUD. Given an Active group's
    /// Frequency + StartDate + active Members + their CollectionOrder, this
    /// deterministically builds every GroupCycle, the Installments each
    /// active member owes for every cycle, and a Pending Payout per cycle for
    /// that cycle's beneficiary - all in a single atomic operation.
    /// </summary>
    public record GenerateGroupCyclesCommand(Guid GroupId) : IRequest<IReadOnlyList<GroupCycleResponse>>;

    public class GenerateGroupCyclesCommandValidator : AbstractValidator<GenerateGroupCyclesCommand>
    {
        public GenerateGroupCyclesCommandValidator()
        {
            RuleFor(x => x.GroupId).NotEmpty().WithMessage("معرّف الجروب مطلوب.");
        }
    }

    public class GenerateGroupCyclesCommandHandler
        : IRequestHandler<GenerateGroupCyclesCommand, IReadOnlyList<GroupCycleResponse>>
    {
        private const int MinimumActiveMembers = 2;

        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public GenerateGroupCyclesCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<IReadOnlyList<GroupCycleResponse>> Handle(
            GenerateGroupCyclesCommand request,
            CancellationToken cancellationToken)
        {
            var group = await _unitOfWork.Repository<Domain.Entities.Group>()
                .GetByIdAsync(request.GroupId, cancellationToken)
                ?? throw new NotFoundException("Group", request.GroupId);

            await GroupAuthorizationGuard.EnsureCanManageAsync(
                _unitOfWork, _currentUser, request.GroupId, cancellationToken);

            // Cycles only make sense once the group has actually been
            // activated - ActivateGroupCommandHandler already enforces the
            // member-count / ContributionAmount / CollectionOrder invariants
            // required to activate, so requiring Active here means we can
            // trust that shape instead of re-deriving it from scratch.
            if (group.Status != Status.Active)
            {
                throw new ConflictException(
                    $"لا يمكن توليد الدورات إلا لجمعية في حالة Active (الحالة الحالية: '{group.Status}').");
            }

            var alreadyGenerated = await _unitOfWork.Repository<Domain.Entities.GroupCycle>()
                .AnyAsync(c => c.GroupId == request.GroupId, cancellationToken);

            if (alreadyGenerated)
            {
                throw new ConflictException("تم توليد دورات هذه الجمعية بالفعل. لا يمكن توليدها أكثر من مرة.");
            }

            var activeMembers = await _unitOfWork.Repository<Domain.Entities.GroupMember>()
                .Query()
                .Include(m => m.User)
                .Where(m => m.GroupId == request.GroupId && m.Status == GroupMemberStatus.Active)
                .OrderBy(m => m.CollectionOrder)
                .ToListAsync(cancellationToken);

            // Defense-in-depth: this is a separate entry point from
            // ActivateGroup, so it must never simply trust that the group's
            // current membership still matches what it looked like at
            // activation time (a member could theoretically have been
            // suspended/withdrawn afterwards).
            if (activeMembers.Count < MinimumActiveMembers)
            {
                throw new ConflictException(
                    $"لا يمكن توليد الدورات بأقل من {MinimumActiveMembers} أعضاء نشطين.");
            }

            if (activeMembers.Any(m => m.ContributionAmount <= 0))
            {
                throw new ConflictException(
                    "كل عضو نشط يجب أن يكون له قيمة مساهمة أكبر من صفر قبل توليد الدورات.");
            }

            var orders = activeMembers.Select(m => m.CollectionOrder).OrderBy(o => o).ToList();
            var isCompleteSequence = orders.SequenceEqual(Enumerable.Range(1, activeMembers.Count));

            if (orders.Count != orders.Distinct().Count() || !isCompleteSequence)
            {
                throw new ConflictException(
                    "ترتيب استلام الأعضاء (CollectionOrder) غير مكتمل أو به تكرار. " +
                    "يجب أن يكون تسلسلاً فريدًا من 1 حتى عدد الأعضاء النشطين.");
            }

            // One cycle per active member (§4.5: NumberOfCycles is tied to
            // the active member count), one beneficiary per cycle in
            // CollectionOrder, and every active member (including that
            // cycle's own beneficiary) owes an Installment each cycle - the
            // beneficiary's own contribution is part of the pot they collect.
            var totalPotPerCycle = activeMembers.Sum(m => m.ContributionAmount);
            var cycleBoundaries = BuildCycleBoundaryDates(group.StartDate, group.Frequency, activeMembers.Count);

            var cycles = new List<Domain.Entities.GroupCycle>(activeMembers.Count);
            var installments = new List<Domain.Entities.Installment>(activeMembers.Count * activeMembers.Count);
            var payouts = new List<Domain.Entities.Payout>(activeMembers.Count);

            for (var i = 0; i < activeMembers.Count; i++)
            {
                var beneficiary = activeMembers[i];
                var cycleId = Guid.NewGuid();
                var cycleStart = cycleBoundaries[i];
                var cycleDue = cycleBoundaries[i + 1].AddDays(-1);

                cycles.Add(new Domain.Entities.GroupCycle
                {
                    Id = cycleId,
                    GroupId = group.Id,
                    CycleNumber = i + 1,
                    StartDate = cycleStart,
                    DueDate = cycleDue,
                    BeneficiaryMemberId = beneficiary.Id,
                    ExpectedPayoutAmount = totalPotPerCycle,
                    // Only the first cycle opens immediately; the rest stay
                    // Pending until their turn comes.
                    Status = i == 0 ? GroupCycleStatus.Active : GroupCycleStatus.Pending,
                });

                foreach (var member in activeMembers)
                {
                    installments.Add(new Domain.Entities.Installment
                    {
                        Id = Guid.NewGuid(),
                        GroupCycleId = cycleId,
                        GroupId = group.Id,
                        GroupMemberId = member.Id,
                        Amount = member.ContributionAmount,
                        DueDate = cycleDue,
                        Status = InstallmentStatus.Pending,
                    });
                }

                payouts.Add(new Domain.Entities.Payout
                {
                    Id = Guid.NewGuid(),
                    GroupId = group.Id,
                    GroupCycleId = cycleId,
                    BeneficiaryMemberId = beneficiary.Id,
                    Amount = totalPotPerCycle,
                    PayoutDate = cycleDue,
                    Status = PayoutStatus.Pending,
                });
            }

            await _unitOfWork.Repository<Domain.Entities.GroupCycle>().AddRangeAsync(cycles, cancellationToken);
            await _unitOfWork.Repository<Domain.Entities.Installment>().AddRangeAsync(installments, cancellationToken);
            await _unitOfWork.Repository<Domain.Entities.Payout>().AddRangeAsync(payouts, cancellationToken);

            await GroupAuditLogger.LogAsync(
                _unitOfWork,
                _currentUser,
                action: "GroupCyclesGenerated",
                groupId: group.Id,
                oldValues: null,
                newValues: new
                {
                    CyclesGenerated = cycles.Count,
                    InstallmentsGenerated = installments.Count,
                    PayoutsGenerated = payouts.Count,
                    TotalPotPerCycle = totalPotPerCycle,
                },
                cancellationToken);

            await NotificationDispatcher.NotifyManyAsync(
                _unitOfWork,
                activeMembers.Select(m => m.UserId),
                title: "بدأت دورات الجمعية",
                message: $"تم توليد {cycles.Count} دورة لجمعية \"{group.Name}\". يمكنك الآن متابعة الأقساط والمواعيد.",
                type: NotificationType.Cycle,
                cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return cycles
                .OrderBy(c => c.CycleNumber)
                .Select(c =>
                {
                    var beneficiary = activeMembers.First(m => m.Id == c.BeneficiaryMemberId);
                    return new GroupCycleResponse(
                        c.Id,
                        c.GroupId,
                        c.CycleNumber,
                        c.StartDate,
                        c.DueDate,
                        c.BeneficiaryMemberId,
                        beneficiary.User?.FirstName,
                        beneficiary.User?.LastName,
                        c.ExpectedPayoutAmount,
                        c.Status.ToString(),
                        c.CreatedAt,
                        c.UpdatedAt);
                })
                .ToList();
        }

        /// <summary>
        /// Returns activeMemberCount + 1 dates: index i is cycle i+1's
        /// StartDate, and index i+1 (the next cycle's StartDate, or one
        /// period past the last cycle) is used to derive cycle i+1's
        /// DueDate as "the day before the next cycle begins".
        /// </summary>
        private static List<DateTime> BuildCycleBoundaryDates(DateTime groupStartDate, Frequency frequency, int cycleCount)
        {
            var boundaries = new List<DateTime>(cycleCount + 1) { groupStartDate };

            for (var i = 0; i < cycleCount; i++)
            {
                boundaries.Add(Advance(boundaries[i], frequency));
            }

            return boundaries;
        }

        private static DateTime Advance(DateTime date, Frequency frequency) => frequency switch
        {
            Frequency.Weekly => date.AddDays(7),
            Frequency.BiWeekly => date.AddDays(14),
            Frequency.Monthly => date.AddMonths(1),
            _ => throw new ArgumentOutOfRangeException(nameof(frequency), frequency, "Frequency غير معروفة."),
        };
    }
}
