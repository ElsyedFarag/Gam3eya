using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Notifications.Common;
using Gam3eya.Application.Features.Wallet.Common;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Gam3eya.Application.Features.Wallet.Commands.SubmitInstaPayReference
{
    public record SubmitInstaPayReferenceCommand(Guid TransactionId, string ReferenceNumber) : IRequest;

    public class SubmitInstaPayReferenceCommandValidator : AbstractValidator<SubmitInstaPayReferenceCommand>
    {
        public SubmitInstaPayReferenceCommandValidator()
        {
            RuleFor(x => x.TransactionId).NotEmpty();

            RuleFor(x => x.ReferenceNumber)
                .NotEmpty().WithMessage("اكتب الرقم المرجعي للتحويل.")
                .MaximumLength(64).WithMessage("الرقم المرجعي طويل جدًا.");
        }
    }

    /// <summary>
    /// Step 2 of the manual InstaPay top-up: the member says "I transferred, here is
    /// the reference number". Nothing is credited - the row just moves to
    /// UnderReview until an admin checks the transfer actually arrived
    /// (ReviewInstaPayTopUpCommand). A typed number can't be trusted by itself, so
    /// there is deliberately no automatic credit here.
    /// </summary>
    public class SubmitInstaPayReferenceCommandHandler : IRequestHandler<SubmitInstaPayReferenceCommand>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly ILogger<SubmitInstaPayReferenceCommandHandler> _logger;

        public SubmitInstaPayReferenceCommandHandler(
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            ILogger<SubmitInstaPayReferenceCommandHandler> logger)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _logger = logger;
        }

        public async Task Handle(SubmitInstaPayReferenceCommand request, CancellationToken cancellationToken)
        {
            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            var repo = _unitOfWork.Repository<Domain.Entities.WalletTopUpTransaction>();

            var transaction = await repo.Query()
                .SingleOrDefaultAsync(
                    t => t.Id == request.TransactionId && t.UserId == userId && t.Provider == PaymentGatewayProvider.InstaPay,
                    cancellationToken)
                ?? throw new NotFoundException("WalletTopUpTransaction", request.TransactionId);

            if (transaction.Status == PaymentGatewayTransactionStatus.UnderReview)
            {
                throw new ConflictException("تم إرسال الرقم المرجعي بالفعل وجاري مراجعته.");
            }

            if (transaction.Status != PaymentGatewayTransactionStatus.Pending)
            {
                throw new ConflictException("طلب الشحن ده خلص ومش بيقبل رقم مرجعي جديد.");
            }

            var reference = InstaPayReference.Normalize(request.ReferenceNumber)
                ?? throw new Gam3eya.Application.Common.Exceptions.ValidationException(
                    "الرقم المرجعي غير صحيح. اكتب الأرقام/الحروف زي ما هي ظاهرة في إيصال التحويل (من 6 إلى 40 خانة).");

            var stored = InstaPayReference.ToStorage(reference);

            if (await IsReferenceUsedAsync(transaction.Id, stored, cancellationToken))
            {
                throw new ConflictException("الرقم المرجعي ده مستخدم قبل كده في طلب شحن تاني.");
            }

            transaction.ProviderTransactionId = stored;
            transaction.Status = PaymentGatewayTransactionStatus.UnderReview;

            await NotificationDispatcher.NotifyAsync(
                _unitOfWork,
                userId,
                title: "تم استلام الرقم المرجعي",
                message: $"جاري مراجعة تحويل إنستاباي بقيمة {transaction.Amount}. هيتضاف الرصيد أول ما نتأكد من التحويل.",
                type: NotificationType.Payment,
                cancellationToken);

            try
            {
                await _unitOfWork.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                // Two requests raced with the same reference: the unique index on
                // ProviderTransactionId stopped the second one. (A C# catch filter
                // can't await, hence the check inside the block.)
                if (await IsReferenceUsedAsync(transaction.Id, stored, cancellationToken))
                {
                    throw new ConflictException("الرقم المرجعي ده مستخدم قبل كده في طلب شحن تاني.");
                }

                throw;
            }

            _logger.LogInformation(
                "[InstaPayTopUp] Reference submitted TopUpId={TopUpId} UserId={UserId} Amount={Amount}",
                transaction.Id, userId, transaction.Amount);
        }

        private Task<bool> IsReferenceUsedAsync(Guid thisTopUpId, string stored, CancellationToken cancellationToken) =>
            _unitOfWork.Repository<Domain.Entities.WalletTopUpTransaction>().Query().AsNoTracking()
                .AnyAsync(t => t.Id != thisTopUpId && t.ProviderTransactionId == stored, cancellationToken);
    }
}
