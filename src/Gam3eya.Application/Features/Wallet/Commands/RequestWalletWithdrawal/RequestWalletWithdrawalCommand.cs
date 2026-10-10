using Gam3eya.Application.Features.FeatureFlags.Common;
using Gam3eya.Application.Common.Validation;
using System.Text.RegularExpressions;
using FluentValidation;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Domain.Enums;
using MediatR;

namespace Gam3eya.Application.Features.Wallet.Commands.RequestWalletWithdrawal
{
    public record RequestWalletWithdrawalCommand(decimal Amount, WithdrawalMethod Method, string Destination) : IRequest<Guid>;

    public class RequestWalletWithdrawalCommandValidator : AbstractValidator<RequestWalletWithdrawalCommand>
    {
        // Egyptian mobile number: 01 + one of the four carrier digits + 8
        // more digits (11 digits total), optionally with a "+20"/"0020"
        // country-code prefix instead of the leading 0.
        private static readonly Regex EgyptianPhoneRegex =
            new(@"^(\+?20|0)?1[0125]\d{8}$", RegexOptions.Compiled);

        private static readonly Regex EmailRegex =
            new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled);

        public RequestWalletWithdrawalCommandValidator()
        {
            RuleFor(x => x.Amount).GreaterThan(0).WithMessage("قيمة السحب يجب أن تكون أكبر من صفر.")
                .HasMoneyPrecision();

            RuleFor(x => x.Method).IsInEnum().WithMessage("وسيلة السحب غير معروفة.");

            RuleFor(x => x.Destination)
                .NotEmpty().WithMessage("يرجى إدخال بيانات الاستلام.")
                .MaximumLength(200);

            // Same field, different expected shape per method - this is
            // exactly what fixing the withdrawal method to this specific
            // list of options is meant to buy: an admin reviewing a
            // request no longer has to guess what a free-text destination
            // means before they can act on it.
            When(x => x.Method == WithdrawalMethod.PayPal, () =>
            {
                RuleFor(x => x.Destination)
                    .Must(d => EmailRegex.IsMatch(d))
                    .WithMessage("يرجى إدخال بريد إلكتروني صحيح مرتبط بحساب PayPal.");
            });

            When(x => x.Method is WithdrawalMethod.MobileWallet or WithdrawalMethod.InstapayPhone, () =>
            {
                RuleFor(x => x.Destination)
                    .Must(d => EgyptianPhoneRegex.IsMatch(d.Replace(" ", string.Empty)))
                    .WithMessage("يرجى إدخال رقم هاتف مصري صحيح (11 رقم يبدأ بـ 010/011/012/015).");
            });

            When(x => x.Method == WithdrawalMethod.InstapayLink, () =>
            {
                RuleFor(x => x.Destination)
                    .Must(d => Uri.TryCreate(d, UriKind.Absolute, out var uri)
                        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
                    .WithMessage("يرجى إدخال رابط دفع Instapay صحيح (يبدأ بـ https://).");
            });
        }
    }

    /// <summary>
    /// Debits the wallet immediately, at request time - not once an
    /// admin later confirms it (see WalletWithdrawalRequest's own doc
    /// comment for why: an immediate debit is what makes the same
    /// balance impossible to request twice while a first request is
    /// still Pending). ReviewWalletWithdrawalCommand's Rejected path
    /// refunds this same amount back.
    /// </summary>
    public class RequestWalletWithdrawalCommandHandler : IRequestHandler<RequestWalletWithdrawalCommand, Guid>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IFeatureFlagService _featureFlags;

        public RequestWalletWithdrawalCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser, IFeatureFlagService featureFlags)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _featureFlags = featureFlags;
        }

        public async Task<Guid> Handle(RequestWalletWithdrawalCommand request, CancellationToken cancellationToken)
        {
            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("Authentication is required.");

            await _featureFlags.EnsureNotPausedAsync(
                EmergencyControls.PauseWithdrawals,
                "السحب متوقف مؤقتًا لأعمال صيانة. أموالك في أمان - حاول مرة أخرى لاحقًا.",
                cancellationToken);

            var withdrawal = new Domain.Entities.WalletWithdrawalRequest
            {
                UserId = userId,
                Amount = request.Amount,
                Status = WalletWithdrawalStatus.Pending,
                Method = request.Method,
                Destination = request.Destination,
            };

            await _unitOfWork.Repository<Domain.Entities.WalletWithdrawalRequest>()
                .AddAsync(withdrawal, cancellationToken);

            // Throws ConflictException (insufficient balance) before the
            // request row above is ever persisted, since both are staged
            // in the same SaveChangesAsync below - a failed debit means
            // this whole request never lands in the database at all.
            await Common.WalletLedger.ApplyAsync(
                _unitOfWork,
                userId,
                WalletTransactionType.Withdrawal,
                -request.Amount,
                $"طلب سحب إلى {request.Destination}",
                referenceId: withdrawal.Id,
                cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return withdrawal.Id;
        }
    }
}
