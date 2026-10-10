using System.Globalization;
using System.Text.Json;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Notifications.Common;
using Gam3eya.Application.Features.Payments.Common;
using Gam3eya.Application.Features.Payments.Dtos;
using Gam3eya.Application.Features.Subscriptions.Common;
using Gam3eya.Contracts.Options;
using Gam3eya.Domain.Enums;
using Gam3eya.Domain.Common;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Gam3eya.Application.Features.Payments.Commands.HandlePaymobWebhook
{
    /// <summary>
    /// <paramref name="TransactionObjJson"/> is the raw JSON text of the
    /// webhook payload's "obj" property (kept as text, not a parsed model,
    /// so <see cref="IPaymentGatewayService.VerifyWebhookSignature"/> can
    /// recompute the HMAC from Paymob's exact original field
    /// representations instead of a reserialized, possibly-different one).
    /// </summary>
    public record HandlePaymobWebhookCommand(string TransactionObjJson, string ReceivedHmac) : IRequest<Unit>;

    /// <summary>
    /// Not a user action - no FluentValidation, no ICurrentUserService.
    /// Called from an [AllowAnonymous] endpoint, so the very first thing
    /// this does is verify the HMAC; everything else in the payload is
    /// untrusted until that passes. Deliberately never throws for
    /// "the payload didn't match anything we expected" cases (unknown
    /// order, already-processed transaction, still-pending wallet flow) -
    /// Paymob interprets a non-2xx response as "please retry", and retrying
    /// something we've legitimately decided to ignore would just repeat
    /// forever. It throws for a bad signature (the controller maps that to
    /// 401 - fine for Paymob to stop retrying on) and for a *real*
    /// persistence failure (so Paymob keeps retrying and the failure is
    /// visible in the logs instead of being silently swallowed).
    ///
    /// Flow: verify HMAC -> read merchant_order_id (Paymob echoes the
    /// "special_reference" we sent on the intention there) -> work out
    /// which of the three transaction tables that id belongs to
    /// (group payment / subscription / wallet top-up) -> hand over to
    /// that flow's own handler. A wallet top-up is looked up in its own
    /// table directly; it never depends on a PaymentGatewayTransaction or
    /// SubscriptionPaymentTransaction lookup missing first.
    ///
    /// Reached from two independent, equally-trusted deliveries of the
    /// same transaction - the real async webhook, and
    /// PaymentsController.ConfirmPaymobRedirect's synchronous fallback for
    /// when that webhook is slow or never arrives - which can genuinely
    /// race each other. Every flow stages *all* of its writes (credit,
    /// status change, ...) into a single SaveChangesAsync, guarded by the
    /// transaction row's RowVersion, so exactly one delivery can commit;
    /// the loser gets a DbUpdateException, which <see cref="Handle"/>
    /// treats as a harmless duplicate only after re-reading the row and
    /// confirming the winner really did settle it.
    /// </summary>
    public class HandlePaymobWebhookCommandHandler : IRequestHandler<HandlePaymobWebhookCommand, Unit>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IPaymentGatewayService _paymentGateway;
        private readonly PaymobOptions _paymobOptions;
        private readonly ILogger<HandlePaymobWebhookCommandHandler> _logger;

        public HandlePaymobWebhookCommandHandler(
            IUnitOfWork unitOfWork,
            IPaymentGatewayService paymentGateway,
            IOptions<PaymobOptions> paymobOptions,
            ILogger<HandlePaymobWebhookCommandHandler> logger)
        {
            _unitOfWork = unitOfWork;
            _paymentGateway = paymentGateway;
            _paymobOptions = paymobOptions.Value;
            _logger = logger;
        }

        public async Task<Unit> Handle(HandlePaymobWebhookCommand request, CancellationToken cancellationToken)
        {
            using var document = JsonDocument.Parse(request.TransactionObjJson);
            var obj = document.RootElement;

            var info = CallbackInfo.Read(obj);

            // Identifiers and flags only - never the HMAC secret, keys or
            // any card data (source_data.pan is deliberately not read here).
            _logger.LogInformation(
                "[PaymobWebhook] Received TransactionId={TransactionId} PaymobOrderId={PaymobOrderId} MerchantOrderId={MerchantOrderId} " +
                "IntegrationId={IntegrationId} Success={Success} Pending={Pending} AmountCents={AmountCents} Currency={Currency}",
                info.TransactionId, info.PaymobOrderId, info.MerchantOrderId,
                info.IntegrationId, info.Success, info.Pending, info.AmountCents, info.Currency);

            if (!_paymentGateway.VerifyWebhookSignature(obj, request.ReceivedHmac))
            {
                _logger.LogWarning(
                    "[PaymobWebhook] HMAC verification failed - callback ignored. TransactionId={TransactionId} MerchantOrderId={MerchantOrderId}",
                    info.TransactionId, info.MerchantOrderId);

                throw new UnauthorizedAccessException("توقيع Webhook غير صالح - تم تجاهل الطلب.");
            }

            _logger.LogInformation("[PaymobWebhook] HMAC verified TransactionId={TransactionId}", info.TransactionId);

            try
            {
                return await ProcessAsync(obj, info, cancellationToken);
            }
            catch (DbUpdateException ex)
            {
                // DbUpdateConcurrencyException (a RowVersion mismatch) and
                // DbUpdateException (e.g. a unique-index violation) both
                // land here. Two deliveries of the same successful
                // transaction - the real webhook and the redirect
                // fallback - can legitimately race, and the one that
                // loses is harmless *if* the winner really did settle the
                // transaction. That must be verified against the database,
                // never assumed: this used to swallow every
                // DbUpdateConcurrencyException unconditionally, which also
                // hid a genuine bug (the very first credit of a brand-new
                // wallet always failed on save) behind a friendly "lost a
                // race" log line while Paymob had already taken the money.
                if (await WasSettledByAnotherDeliveryAsync(info, cancellationToken))
                {
                    _logger.LogInformation(
                        "[PaymobWebhook] Concurrent duplicate delivery ignored - another delivery already settled it. TransactionId={TransactionId} MerchantOrderId={MerchantOrderId}",
                        info.TransactionId, info.MerchantOrderId);

                    return Unit.Value;
                }

                _logger.LogError(
                    ex,
                    "[PaymobWebhook] Saving this callback failed and no other delivery settled it - not swallowing, so Paymob will retry. TransactionId={TransactionId} MerchantOrderId={MerchantOrderId}",
                    info.TransactionId, info.MerchantOrderId);

                throw;
            }
        }

        private async Task<Unit> ProcessAsync(JsonElement obj, CallbackInfo info, CancellationToken cancellationToken)
        {
            if (info.MerchantOrderId is not { } merchantOrderId)
            {
                // Names only - never values - of what Paymob sent under
                // "order", so an unexpected payload shape is diagnosable
                // from the log without leaking anything sensitive.
                _logger.LogWarning(
                    "[PaymobWebhook] Verified callback has no recognizable merchant_order_id (special_reference) - nothing to match it to. TransactionId={TransactionId} OrderObjectKeys={OrderObjectKeys}",
                    info.TransactionId, DescribeOrderKeys(obj));
                return Unit.Value;
            }

            var target = await ResolveTargetAsync(merchantOrderId, cancellationToken);

            switch (target)
            {
                case CallbackTarget.WalletTopUp:
                    return await HandleWalletTopUpWebhookAsync(obj, info, merchantOrderId, cancellationToken);

                case CallbackTarget.Subscription:
                    return await HandleSubscriptionWebhookAsync(obj, info, merchantOrderId, cancellationToken);

                case CallbackTarget.GroupPayment:
                    return await HandleGroupPaymentWebhookAsync(obj, info, merchantOrderId, cancellationToken);

                case CallbackTarget.Ambiguous:
                    // Every MerchantOrderId is a fresh random Guid, so this
                    // "can't happen" - but if it ever did, crediting the
                    // wrong kind of transaction would be worse than
                    // crediting none, so nothing is touched.
                    _logger.LogCritical(
                        "[PaymobWebhook] MerchantOrderId {MerchantOrderId} matches more than one transaction table - ignored, needs manual review.",
                        merchantOrderId);
                    return Unit.Value;

                default:
                    _logger.LogWarning(
                        "[PaymobWebhook] Verified callback references an unknown MerchantOrderId {MerchantOrderId}.",
                        merchantOrderId);
                    return Unit.Value;
            }
        }

        private enum CallbackTarget
        {
            Unknown,
            GroupPayment,
            Subscription,
            WalletTopUp,
            Ambiguous,
        }

        /// <summary>
        /// Paymob's notification_url is one fixed URL for the whole account,
        /// so this one endpoint receives callbacks for three unrelated
        /// kinds of checkout. Each kind has its own tracking table; the
        /// merchant order id says which one this callback is about.
        /// </summary>
        private async Task<CallbackTarget> ResolveTargetAsync(Guid merchantOrderId, CancellationToken cancellationToken)
        {
            var isWalletTopUp = await _unitOfWork.Repository<Domain.Entities.WalletTopUpTransaction>()
                .Query()
                .AnyAsync(t => t.MerchantOrderId == merchantOrderId, cancellationToken);

            var isSubscription = await _unitOfWork.Repository<Domain.Entities.SubscriptionPaymentTransaction>()
                .Query()
                .AnyAsync(t => t.MerchantOrderId == merchantOrderId, cancellationToken);

            var isGroupPayment = await _unitOfWork.Repository<Domain.Entities.PaymentGatewayTransaction>()
                .Query()
                .AnyAsync(t => t.MerchantOrderId == merchantOrderId, cancellationToken);

            var matches = (isWalletTopUp ? 1 : 0) + (isSubscription ? 1 : 0) + (isGroupPayment ? 1 : 0);

            if (matches > 1)
            {
                return CallbackTarget.Ambiguous;
            }

            if (isWalletTopUp)
            {
                return CallbackTarget.WalletTopUp;
            }

            if (isSubscription)
            {
                return CallbackTarget.Subscription;
            }

            return isGroupPayment ? CallbackTarget.GroupPayment : CallbackTarget.Unknown;
        }

        /// <summary>
        /// After a failed SaveChangesAsync: did a concurrent delivery
        /// already settle this transaction? Reads the row fresh
        /// (AsNoTracking - the tracked copy still holds this delivery's
        /// own unsaved edits). A successful delivery is only "already
        /// handled" once the row is Completed; a failure delivery is
        /// satisfied by Completed or Failed. Any error while re-checking
        /// counts as "no" so the original failure is surfaced, not hidden.
        /// </summary>
        private async Task<bool> WasSettledByAnotherDeliveryAsync(CallbackInfo info, CancellationToken cancellationToken)
        {
            if (info.MerchantOrderId is not { } merchantOrderId)
            {
                return false;
            }

            try
            {
                var status =
                    await _unitOfWork.Repository<Domain.Entities.WalletTopUpTransaction>()
                        .Query().AsNoTracking()
                        .Where(t => t.MerchantOrderId == merchantOrderId)
                        .Select(t => (PaymentGatewayTransactionStatus?)t.Status)
                        .FirstOrDefaultAsync(cancellationToken)
                    ?? await _unitOfWork.Repository<Domain.Entities.SubscriptionPaymentTransaction>()
                        .Query().AsNoTracking()
                        .Where(t => t.MerchantOrderId == merchantOrderId)
                        .Select(t => (PaymentGatewayTransactionStatus?)t.Status)
                        .FirstOrDefaultAsync(cancellationToken)
                    ?? await _unitOfWork.Repository<Domain.Entities.PaymentGatewayTransaction>()
                        .Query().AsNoTracking()
                        .Where(t => t.MerchantOrderId == merchantOrderId)
                        .Select(t => (PaymentGatewayTransactionStatus?)t.Status)
                        .FirstOrDefaultAsync(cancellationToken);

                if (status is null)
                {
                    return false;
                }

                var deliveryWasSuccess = info.Success && !info.Pending;

                return status == PaymentGatewayTransactionStatus.Completed
                    || (!deliveryWasSuccess && status == PaymentGatewayTransactionStatus.Failed);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[PaymobWebhook] Could not re-read the transaction after a failed save.");
                return false;
            }
        }

        /// <summary>
        /// Checks a verified *successful* callback must pass before it settles a group-payment or
        /// subscription transaction (the wallet branch runs the same two checks inline). The HMAC
        /// proves the payload was produced by Paymob, but merchant_order_id - the only thing that
        /// ties the payload to OUR transaction - is not among the signed fields, so a genuine, signed
        /// payment for something cheap could otherwise be replayed against a different pending
        /// transaction:
        ///  1. the signed amount/currency must equal what this checkout was quoted at;
        ///  2. one real Paymob transaction can settle only ONE thing, across all three tables.
        /// Returns false (logged for manual reconciliation) if either fails - nothing is changed.
        /// </summary>
        private async Task<bool> PassesSettlementChecksAsync(
            CallbackInfo info,
            decimal expectedAmount,
            Guid transactionId,
            string? providerTransactionId,
            string kind,
            CancellationToken cancellationToken)
        {
            var expectedAmountCents = MoneyConversion.ToPaymobAmountCents(expectedAmount);
            var currencyMatches = info.Currency is null
                || string.Equals(info.Currency, _paymobOptions.Currency, StringComparison.OrdinalIgnoreCase);

            if (info.AmountCents != expectedAmountCents || !currencyMatches)
            {
                _logger.LogCritical(
                    "[PaymobWebhook] RECONCILIATION NEEDED: a verified successful Paymob payment does not match this {Kind} transaction, so NOTHING was settled. " +
                    "TransactionId={TransactionId} ExpectedAmountCents={ExpectedAmountCents} ReceivedAmountCents={ReceivedAmountCents} " +
                    "ExpectedCurrency={ExpectedCurrency} ReceivedCurrency={ReceivedCurrency} ProviderTransactionId={ProviderTransactionId}",
                    kind, transactionId, expectedAmountCents, info.AmountCents,
                    _paymobOptions.Currency, info.Currency, providerTransactionId);
                return false;
            }

            if (providerTransactionId is not null
                && await IsProviderTransactionAlreadyCreditedAsync(providerTransactionId, transactionId, cancellationToken))
            {
                _logger.LogCritical(
                    "[PaymobWebhook] Paymob transaction {ProviderTransactionId} has already settled a different transaction - refusing to settle {Kind} TransactionId={TransactionId} with it.",
                    providerTransactionId, kind, transactionId);
                return false;
            }

            return true;
        }

        /// <summary>
        /// True if this Paymob transaction id already completed some OTHER wallet top-up, subscription
        /// or group payment. (The unique database index only spans the wallet top-up table, so the
        /// other two are checked here.)
        /// </summary>
        private async Task<bool> IsProviderTransactionAlreadyCreditedAsync(
            string providerTransactionId,
            Guid excludeTransactionId,
            CancellationToken cancellationToken)
        {
            if (await _unitOfWork.Repository<Domain.Entities.WalletTopUpTransaction>().Query().AnyAsync(
                    t => t.Id != excludeTransactionId
                        && t.ProviderTransactionId == providerTransactionId
                        && t.Status == PaymentGatewayTransactionStatus.Completed,
                    cancellationToken))
            {
                return true;
            }

            if (await _unitOfWork.Repository<Domain.Entities.SubscriptionPaymentTransaction>().Query().AnyAsync(
                    t => t.Id != excludeTransactionId
                        && t.ProviderTransactionId == providerTransactionId
                        && t.Status == PaymentGatewayTransactionStatus.Completed,
                    cancellationToken))
            {
                return true;
            }

            return await _unitOfWork.Repository<Domain.Entities.PaymentGatewayTransaction>().Query().AnyAsync(
                t => t.Id != excludeTransactionId
                    && t.ProviderTransactionId == providerTransactionId
                    && t.Status == PaymentGatewayTransactionStatus.Completed,
                cancellationToken);
        }

        // =====================================================
        // Callback payload helpers - typed, exception-free reads
        // of the fields this handler needs. Nothing here logs or
        // returns card data.
        // =====================================================

        private readonly record struct CallbackInfo(
            long? TransactionId,
            Guid? MerchantOrderId,
            bool Success,
            bool Pending,
            long? AmountCents,
            string? Currency,
            bool IsRefunded,
            bool IsVoided,
            long? IntegrationId,
            long? PaymobOrderId)
        {
            public static CallbackInfo Read(JsonElement obj) => new(
                ReadLong(obj, "id"),
                ReadMerchantOrderId(obj),
                ReadBool(obj, "success"),
                ReadBool(obj, "pending"),
                ReadLong(obj, "amount_cents"),
                ReadString(obj, "currency"),
                ReadBool(obj, "is_refunded"),
                ReadBool(obj, "is_voided"),
                ReadLong(obj, "integration_id"),
                ReadNestedLong(obj, "order", "id"));
        }

        /// <summary>
        /// Paymob documents that the intention's "special_reference" comes
        /// back in the transaction callback as "merchant_order_id" - under
        /// "order" in the async webhook's JSON (obj.order.merchant_order_id),
        /// and as a plain merchant_order_id query parameter on the browser
        /// redirect (which PaymobRedirectMapper reshapes into that same
        /// nested form). A top-level merchant_order_id is accepted too as a
        /// defensive fallback for a differently-shaped payload.
        /// </summary>
        private static Guid? ReadMerchantOrderId(JsonElement obj)
        {
            if (obj.ValueKind == JsonValueKind.Object
                && obj.TryGetProperty("order", out var order)
                && order.ValueKind == JsonValueKind.Object
                && order.TryGetProperty("merchant_order_id", out var nested)
                && TryReadGuid(nested, out var fromOrder))
            {
                return fromOrder;
            }

            if (obj.ValueKind == JsonValueKind.Object
                && obj.TryGetProperty("merchant_order_id", out var topLevel)
                && TryReadGuid(topLevel, out var fromTopLevel))
            {
                return fromTopLevel;
            }

            return null;
        }

        private static bool TryReadGuid(JsonElement element, out Guid value)
        {
            value = default;
            return element.ValueKind == JsonValueKind.String
                && Guid.TryParse(element.GetString(), out value);
        }

        private static bool ReadBool(JsonElement obj, string name) =>
            obj.ValueKind == JsonValueKind.Object
            && obj.TryGetProperty(name, out var element)
            && element.ValueKind == JsonValueKind.True;

        private static long? ReadLong(JsonElement obj, string name)
        {
            if (obj.ValueKind != JsonValueKind.Object || !obj.TryGetProperty(name, out var element))
            {
                return null;
            }

            return element.ValueKind switch
            {
                JsonValueKind.Number when element.TryGetInt64(out var number) => number,
                JsonValueKind.String when long.TryParse(
                    element.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) => parsed,
                _ => null,
            };
        }

        private static long? ReadNestedLong(JsonElement obj, string parent, string name) =>
            obj.ValueKind == JsonValueKind.Object
            && obj.TryGetProperty(parent, out var inner)
            && inner.ValueKind == JsonValueKind.Object
                ? ReadLong(inner, name)
                : null;

        private static string? ReadString(JsonElement obj, string name) =>
            obj.ValueKind == JsonValueKind.Object
            && obj.TryGetProperty(name, out var element)
            && element.ValueKind == JsonValueKind.String
                ? element.GetString()
                : null;

        private static string DescribeOrderKeys(JsonElement obj)
        {
            if (obj.ValueKind == JsonValueKind.Object
                && obj.TryGetProperty("order", out var order)
                && order.ValueKind == JsonValueKind.Object)
            {
                return string.Join(",", order.EnumerateObject().Select(p => p.Name));
            }

            return "(no order object)";
        }

        // =====================================================
        // Group-contribution checkouts (PaymentGatewayTransaction)
        // =====================================================

        private async Task<Unit> HandleGroupPaymentWebhookAsync(
            JsonElement obj,
            CallbackInfo info,
            Guid merchantOrderId,
            CancellationToken cancellationToken)
        {
            var transaction = await _unitOfWork.Repository<Domain.Entities.PaymentGatewayTransaction>()
                .Query()
                .SingleOrDefaultAsync(t => t.MerchantOrderId == merchantOrderId, cancellationToken);

            if (transaction is null)
            {
                _logger.LogWarning(
                    "Paymob webhook had a valid signature but no group-payment transaction for MerchantOrderId {MerchantOrderId}.",
                    merchantOrderId);
                return Unit.Value;
            }

            if (transaction.Status != PaymentGatewayTransactionStatus.Pending)
            {
                // Normally just an already-settled transaction - Paymob is
                // documented to sometimes send more than one delivery of
                // the same webhook, and that's an idempotent no-op.
                //
                // The one case worth flagging loudly: ExpireStalePaymentGatewayTransactionsCommand
                // marks abandoned Pending transactions Failed after an
                // hour of silence, on the assumption nobody ever finished
                // checkout. If Paymob's webhook for an actual *success*
                // shows up after that (rare - checkouts settle in
                // minutes, not hours - but not impossible), silently
                // no-op'ing here would mean Paymob genuinely captured
                // money that our own records call Failed, with nothing
                // left to reconcile it. This can't be safely
                // auto-resolved from inside a webhook handler (creating a
                // Payment/crediting an installment based on a signal this
                // late deserves a human looking at Paymob's dashboard
                // first) - so it's surfaced as a loud, actionable log
                // entry instead of being lost.
                var webhookReportsSuccess = obj.TryGetProperty("success", out var lateSuccessEl)
                    && lateSuccessEl.GetBoolean();

                if (webhookReportsSuccess && transaction.Status == PaymentGatewayTransactionStatus.Failed)
                {
                    _logger.LogCritical(
                        "RECONCILIATION NEEDED: Paymob reported a successful payment for " +
                        "MerchantOrderId {MerchantOrderId} (GroupMemberId {GroupMemberId}, Amount {Amount}) " +
                        "after it had already been marked Failed (likely by the stale-transaction expiry " +
                        "sweep). No Payment was recorded automatically - check Paymob's dashboard for this " +
                        "order and, if it genuinely succeeded, record the payment manually.",
                        transaction.MerchantOrderId,
                        transaction.GroupMemberId,
                        transaction.Amount);
                }

                return Unit.Value;
            }

            var pending = obj.TryGetProperty("pending", out var pendingEl) && pendingEl.GetBoolean();
            if (pending)
            {
                // Still waiting on an async step (e.g. wallet confirmation)
                // - a later callback will carry the real outcome.
                return Unit.Value;
            }

            var success = obj.TryGetProperty("success", out var successEl) && successEl.GetBoolean();
            var providerTransactionId = obj.TryGetProperty("id", out var idEl) ? idEl.ToString() : null;

            if (!success)
            {
                await MarkFailedAsync(transaction, providerTransactionId, cancellationToken);
                return Unit.Value;
            }

            if (!await PassesSettlementChecksAsync(
                    info, transaction.Amount, transaction.Id, providerTransactionId, "GroupPayment", cancellationToken))
            {
                return Unit.Value;
            }

            await CompleteAsync(transaction, providerTransactionId, cancellationToken);
            return Unit.Value;
        }


        private async Task MarkFailedAsync(
            Domain.Entities.PaymentGatewayTransaction transaction,
            string? providerTransactionId,
            CancellationToken cancellationToken)
        {
            transaction.Status = PaymentGatewayTransactionStatus.Failed;
            transaction.ProviderTransactionId = providerTransactionId;
            transaction.FailureReason = "فشلت عملية الدفع أو تم رفضها من بوابة الدفع.";

            _unitOfWork.Repository<Domain.Entities.PaymentGatewayTransaction>().Update(transaction);

            await NotificationDispatcher.NotifyAsync(
                _unitOfWork,
                transaction.InitiatedByUserId,
                title: "فشلت عملية الدفع",
                message: $"لم تكتمل عملية الدفع الإلكتروني بقيمة {transaction.Amount}. برجاء المحاولة مرة أخرى أو استخدام وسيلة دفع أخرى.",
                type: NotificationType.Payment,
                cancellationToken);

            await ExternalMessageDispatcher.EnqueueAsync(
                _unitOfWork,
                transaction.InitiatedByUserId,
                $"فشلت عملية الدفع الإلكتروني بقيمة {transaction.Amount}. برجاء المحاولة مرة أخرى عبر التطبيق.",
                cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        /// <summary>
        /// Records the real Payment. Every allocation is re-validated
        /// against each installment's *current* remaining balance - time
        /// has passed since checkout started, and another payment could
        /// have landed on the same installment in the meantime. Money
        /// Paymob actually captured is never silently dropped: any
        /// allocation that no longer fully fits is capped to whatever
        /// remains, the Payment is recorded for the capped total (so it's
        /// never overstated relative to its own allocations), and if that
        /// leaves anything uncovered, an Owner/Manager is notified to
        /// reconcile it manually (e.g. apply it to a different open
        /// installment via the normal CreatePayment flow) - this is
        /// expected to be rare in practice since checkout normally
        /// completes within minutes of initiation.
        /// </summary>
        private async Task CompleteAsync(
            Domain.Entities.PaymentGatewayTransaction transaction,
            string? providerTransactionId,
            CancellationToken cancellationToken)
        {
            var requestedAllocations =
                JsonSerializer.Deserialize<List<PaymentAllocationRequestItem>>(transaction.AllocationsJson)
                ?? [];

            var installmentIds = requestedAllocations.Select(a => a.InstallmentId).ToList();

            var installments = await _unitOfWork.Repository<Domain.Entities.Installment>()
                .Query()
                .Where(i => installmentIds.Contains(i.Id))
                .ToListAsync(cancellationToken);

            var installmentsById = installments.ToDictionary(i => i.Id);

            var appliedAllocations = new List<(Domain.Entities.Installment Installment, decimal Amount)>();
            var uncoveredAmount = 0m;

            foreach (var requested in requestedAllocations)
            {
                if (!installmentsById.TryGetValue(requested.InstallmentId, out var installment)
                    || installment.GroupId != transaction.GroupId
                    || installment.GroupMemberId != transaction.GroupMemberId
                    || installment.Status == InstallmentStatus.Cancelled)
                {
                    uncoveredAmount += requested.Amount;
                    continue;
                }

                var appliedAmount = Math.Min(requested.Amount, installment.RemainingAmount);
                uncoveredAmount += requested.Amount - appliedAmount;

                if (appliedAmount > 0)
                {
                    appliedAllocations.Add((installment, appliedAmount));
                }
            }

            var appliedTotal = appliedAllocations.Sum(a => a.Amount);

            Domain.Entities.Payment? payment = null;

            if (appliedTotal > 0)
            {
                payment = new Domain.Entities.Payment
                {
                    GroupId = transaction.GroupId,
                    GroupMemberId = transaction.GroupMemberId,
                    Amount = appliedTotal,
                    PaymentMethod = PaymentMethod.CreditCard,
                    ReferenceNumber = providerTransactionId,
                    Notes = "دفعة عبر بوابة الدفع الإلكتروني (Paymob).",
                    RecordedByUserId = transaction.InitiatedByUserId,
                };

                await _unitOfWork.Repository<Domain.Entities.Payment>().AddAsync(payment, cancellationToken);

                var utcNow = DateTime.UtcNow;

                foreach (var (installment, amount) in appliedAllocations)
                {
                    await _unitOfWork.Repository<Domain.Entities.PaymentAllocation>().AddAsync(
                        new Domain.Entities.PaymentAllocation
                        {
                            Payment = payment,
                            InstallmentId = installment.Id,
                            AllocatedAmount = amount,
                        },
                        cancellationToken);

                    installment.PaidAmount += amount;
                    InstallmentStatusCalculator.Recalculate(installment, utcNow);
                    _unitOfWork.Repository<Domain.Entities.Installment>().Update(installment);
                }

                await PaymentAuditLogger.LogAsync(
                    _unitOfWork,
                    transaction.InitiatedByUserId,
                    ipAddress: null,
                    userAgent: "Paymob-Webhook",
                    action: "PaymentRecordedViaGateway",
                    paymentId: payment.Id,
                    oldValues: null,
                    newValues: new { transaction.GroupId, transaction.GroupMemberId, appliedTotal, Allocations = requestedAllocations },
                    cancellationToken);

                await NotificationDispatcher.NotifyAsync(
                    _unitOfWork,
                    transaction.InitiatedByUserId,
                    title: "تم الدفع بنجاح",
                    message: $"تم تسجيل دفعة بقيمة {appliedTotal} عبر بوابة الدفع الإلكتروني.",
                    type: NotificationType.Payment,
                    cancellationToken);

                await ExternalMessageDispatcher.EnqueueAsync(
                    _unitOfWork,
                    transaction.InitiatedByUserId,
                    $"تم بنجاح تسجيل دفعتك بقيمة {appliedTotal} عبر بوابة الدفع الإلكتروني. شكرًا لك.",
                    cancellationToken);
            }

            transaction.Status = PaymentGatewayTransactionStatus.Completed;
            transaction.ProviderTransactionId = providerTransactionId;
            transaction.PaymentId = payment?.Id;

            if (uncoveredAmount > 0)
            {
                transaction.FailureReason =
                    $"تم تحصيل المبلغ بنجاح لكن {uncoveredAmount} منه لم يتم تخصيصه تلقائيًا " +
                    "(تغيّر رصيد القسط أثناء إتمام الدفع) - يحتاج مراجعة يدوية.";

                await NotifyManagersOfUnallocatedAmountAsync(transaction, uncoveredAmount, cancellationToken);
            }

            _unitOfWork.Repository<Domain.Entities.PaymentGatewayTransaction>().Update(transaction);

            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        private async Task NotifyManagersOfUnallocatedAmountAsync(
            Domain.Entities.PaymentGatewayTransaction transaction,
            decimal uncoveredAmount,
            CancellationToken cancellationToken)
        {
            var managerRoles = new[] { GroupMemberRole.Owner, GroupMemberRole.Manager };

            var managerUserIds = await _unitOfWork.Repository<Domain.Entities.GroupMember>()
                .Query()
                .Where(m => m.GroupId == transaction.GroupId
                            && m.Status == GroupMemberStatus.Active
                            && managerRoles.Contains(m.Role))
                .Select(m => m.UserId)
                .ToListAsync(cancellationToken);

            await NotificationDispatcher.NotifyManyAsync(
                _unitOfWork,
                managerUserIds,
                title: "دفعة تحتاج مراجعة يدوية",
                message: $"تم تحصيل دفعة عبر بوابة الدفع لكن {uncoveredAmount} منها لم يتم تخصيصه على أي قسط تلقائيًا - برجاء المراجعة.",
                type: NotificationType.Payment,
                cancellationToken);
        }

        // =====================================================
        // Subscription checkouts (SubscriptionPaymentTransaction)
        // =====================================================

        private async Task<Unit> HandleSubscriptionWebhookAsync(
            JsonElement obj,
            CallbackInfo info,
            Guid merchantOrderId,
            CancellationToken cancellationToken)
        {
            var transaction = await _unitOfWork.Repository<Domain.Entities.SubscriptionPaymentTransaction>()
                .Query()
                .Include(t => t.Plan)
                .SingleOrDefaultAsync(t => t.MerchantOrderId == merchantOrderId, cancellationToken);

            if (transaction is null)
            {
                _logger.LogWarning(
                    "Paymob webhook had a valid signature but no subscription transaction for MerchantOrderId {MerchantOrderId}.",
                    merchantOrderId);
                return Unit.Value;
            }

            if (transaction.Status != PaymentGatewayTransactionStatus.Pending)
            {
                // Same idempotent no-op as the group-payment path - Paymob
                // may re-deliver the same webhook more than once.
                return Unit.Value;
            }

            var pending = obj.TryGetProperty("pending", out var pendingEl) && pendingEl.GetBoolean();
            if (pending)
            {
                return Unit.Value;
            }

            var success = obj.TryGetProperty("success", out var successEl) && successEl.GetBoolean();
            var providerTransactionId = obj.TryGetProperty("id", out var idEl) ? idEl.ToString() : null;

            if (!success)
            {
                await MarkSubscriptionFailedAsync(transaction, providerTransactionId, cancellationToken);
                return Unit.Value;
            }

            if (!await PassesSettlementChecksAsync(
                    info, transaction.Amount, transaction.Id, providerTransactionId, "Subscription", cancellationToken))
            {
                return Unit.Value;
            }

            await CompleteSubscriptionAsync(transaction, providerTransactionId, cancellationToken);
            return Unit.Value;
        }

        private async Task MarkSubscriptionFailedAsync(
            Domain.Entities.SubscriptionPaymentTransaction transaction,
            string? providerTransactionId,
            CancellationToken cancellationToken)
        {
            transaction.Status = PaymentGatewayTransactionStatus.Failed;
            transaction.ProviderTransactionId = providerTransactionId;
            transaction.FailureReason = "فشلت عملية الدفع أو تم رفضها من بوابة الدفع.";

            _unitOfWork.Repository<Domain.Entities.SubscriptionPaymentTransaction>().Update(transaction);

            await NotificationDispatcher.NotifyAsync(
                _unitOfWork,
                transaction.UserId,
                title: "فشلت عملية الاشتراك",
                message: $"لم تكتمل عملية دفع اشتراك \"{transaction.Plan.Name}\". برجاء المحاولة مرة أخرى أو استخدام وسيلة دفع أخرى.",
                type: NotificationType.System,
                cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        /// <summary>
        /// Applies the paid plan to the user's Subscription row - creating
        /// it on the default plan first via SubscriptionLimitGuard if this
        /// is their very first-ever subscription action, then immediately
        /// overwriting it with what was actually paid for. Always starts a
        /// fresh period from *now* (not stacked onto any remaining time on
        /// the old plan) - simplest possible behavior for the manual-
        /// renewal model, and matches what a person paying for "Basic,
        /// monthly" today would expect: 30 days of Basic starting today.
        /// </summary>
        private async Task CompleteSubscriptionAsync(
            Domain.Entities.SubscriptionPaymentTransaction transaction,
            string? providerTransactionId,
            CancellationToken cancellationToken)
        {
            var subscription = await SubscriptionLimitGuard.GetOrCreateAsync(
                _unitOfWork, transaction.UserId, cancellationToken);

            var utcNow = DateTime.UtcNow;
            var periodLength = transaction.BillingCycle == BillingCycle.Yearly
                ? TimeSpan.FromDays(365)
                : TimeSpan.FromDays(30);

            subscription.PlanId = transaction.PlanId;
            subscription.Plan = transaction.Plan;
            subscription.Status = SubscriptionStatus.Active;
            subscription.BillingCycle = transaction.BillingCycle;
            subscription.CurrentPeriodStart = utcNow;
            subscription.CurrentPeriodEnd = utcNow.Add(periodLength);
            subscription.CanceledAt = null;
            subscription.ExpiryReminderSentAt = null;

            _unitOfWork.Repository<Domain.Entities.Subscription>().Update(subscription);

            transaction.Status = PaymentGatewayTransactionStatus.Completed;
            transaction.ProviderTransactionId = providerTransactionId;

            _unitOfWork.Repository<Domain.Entities.SubscriptionPaymentTransaction>().Update(transaction);

            await NotificationDispatcher.NotifyAsync(
                _unitOfWork,
                transaction.UserId,
                title: "تم تفعيل الاشتراك",
                message: $"تم تفعيل باقة \"{transaction.Plan.Name}\" بنجاح، سارية لحد {subscription.CurrentPeriodEnd:yyyy-MM-dd}.",
                type: NotificationType.System,
                cancellationToken);

            await ExternalMessageDispatcher.EnqueueAsync(
                _unitOfWork,
                transaction.UserId,
                $"تم تفعيل باقة \"{transaction.Plan.Name}\" بنجاح، سارية لحد {subscription.CurrentPeriodEnd:yyyy-MM-dd}. شكرًا لك.",
                cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }
        // =====================================================
        // Wallet top-ups (WalletTopUpTransaction)
        // =====================================================

        /// <summary>
        /// Credits the user's wallet for a verified, successful Paymob
        /// payment - the only server-side path that ever adds top-up money
        /// to a wallet (the browser redirect fallback funnels into this
        /// same method via HandlePaymobWebhookCommand).
        ///
        /// Everything that must happen together is staged first and
        /// committed by ONE SaveChangesAsync: the ledger row + Wallet.Balance
        /// (WalletLedger.ApplyAsync), the top-up's Completed status,
        /// ProviderTransactionId and WalletTransactionId, and the
        /// notifications. SQL Server runs that as a single transaction, so
        /// a credit can never exist without a Completed top-up or the other
        /// way round. Exactly-once is enforced three ways: the Status check
        /// below, the top-up row's RowVersion (the loser of a webhook /
        /// redirect race fails its UPDATE and rolls back its whole credit),
        /// and the unique indexes added by the
        /// AddWalletTopUpIdempotencyIndexes migration.
        /// </summary>
        private async Task<Unit> HandleWalletTopUpWebhookAsync(
            JsonElement obj,
            CallbackInfo info,
            Guid merchantOrderId,
            CancellationToken cancellationToken)
        {
            var topUps = _unitOfWork.Repository<Domain.Entities.WalletTopUpTransaction>();

            var transaction = await topUps.Query()
                .SingleOrDefaultAsync(t => t.MerchantOrderId == merchantOrderId, cancellationToken);

            if (transaction is null)
            {
                _logger.LogWarning(
                    "[WalletTopUp] Verified callback references an unknown MerchantOrderId {MerchantOrderId}.",
                    merchantOrderId);
                return Unit.Value;
            }

            if (transaction.Provider == PaymentGatewayProvider.InstaPay)
            {
                // A manual InstaPay top-up is only ever settled by an admin's review
                // (ReviewInstaPayTopUpCommand). Its MerchantOrderId was never sent to
                // Paymob, so a callback naming it can only be a mismatched/replayed one.
                _logger.LogWarning(
                    "[WalletTopUp] Paymob callback ignored: TopUpId={TopUpId} is a manual {Provider} top-up.",
                    transaction.Id, transaction.Provider);
                return Unit.Value;
            }

            _logger.LogInformation(
                "[WalletTopUp] Found TopUpId={TopUpId} UserId={UserId} Status={Status} Amount={Amount}",
                transaction.Id, transaction.UserId, transaction.Status, transaction.Amount);

            if (transaction.Status == PaymentGatewayTransactionStatus.Completed)
            {
                // Paymob may deliver the same webhook more than once, and
                // the redirect fallback delivers it a second time on
                // purpose - already credited, nothing more to do.
                _logger.LogInformation(
                    "[WalletTopUp] Duplicate callback ignored TopUpId={TopUpId} (already Completed)",
                    transaction.Id);
                return Unit.Value;
            }

            if (info.Pending)
            {
                _logger.LogInformation(
                    "[WalletTopUp] Callback is still pending - waiting for the final outcome. TopUpId={TopUpId}",
                    transaction.Id);
                return Unit.Value;
            }

            if (info.IsRefunded || info.IsVoided)
            {
                _logger.LogWarning(
                    "[WalletTopUp] Refund/void callback ignored - it is never a credit. TopUpId={TopUpId}",
                    transaction.Id);
                return Unit.Value;
            }

            var providerTransactionId = info.TransactionId?.ToString(CultureInfo.InvariantCulture);

            if (!info.Success)
            {
                if (transaction.Status == PaymentGatewayTransactionStatus.Failed)
                {
                    _logger.LogInformation(
                        "[WalletTopUp] Duplicate callback ignored TopUpId={TopUpId} (already Failed)",
                        transaction.Id);
                    return Unit.Value;
                }

                transaction.Status = PaymentGatewayTransactionStatus.Failed;
                transaction.ProviderTransactionId = providerTransactionId;
                transaction.FailureReason = "فشلت عملية الدفع أو تم رفضها من بوابة الدفع.";

                await NotificationDispatcher.NotifyAsync(
                    _unitOfWork,
                    transaction.UserId,
                    title: "فشلت عملية شحن المحفظة",
                    message: $"لم تكتمل عملية شحن المحفظة بقيمة {transaction.Amount}. برجاء المحاولة مرة أخرى.",
                    type: NotificationType.Payment,
                    cancellationToken);

                await _unitOfWork.SaveChangesAsync(cancellationToken);

                _logger.LogWarning(
                    "[WalletTopUp] Failed TopUpId={TopUpId} UserId={UserId} ProviderTransactionId={ProviderTransactionId}",
                    transaction.Id, transaction.UserId, providerTransactionId);
                return Unit.Value;
            }

            // ---- success: validate before a single cent is credited ----

            // The redirect fallback's HMAC does not cover merchant_order_id,
            // so the signed amount/currency must be tied back to *this*
            // top-up before crediting it.
            var expectedAmountCents = MoneyConversion.ToPaymobAmountCents(transaction.Amount);
            var currencyMatches = info.Currency is null
                || string.Equals(info.Currency, _paymobOptions.Currency, StringComparison.OrdinalIgnoreCase);

            if (info.AmountCents != expectedAmountCents || !currencyMatches)
            {
                _logger.LogCritical(
                    "[WalletTopUp] RECONCILIATION NEEDED: a verified successful Paymob payment does not match the top-up, so NOTHING was credited. " +
                    "TopUpId={TopUpId} ExpectedAmountCents={ExpectedAmountCents} ReceivedAmountCents={ReceivedAmountCents} " +
                    "ExpectedCurrency={ExpectedCurrency} ReceivedCurrency={ReceivedCurrency} ProviderTransactionId={ProviderTransactionId}",
                    transaction.Id, expectedAmountCents, info.AmountCents,
                    _paymobOptions.Currency, info.Currency, providerTransactionId);
                return Unit.Value;
            }

            if (providerTransactionId is not null)
            {
                // One real Paymob payment can only ever fund ONE top-up. Without
                // this, a genuine paid redirect could be replayed against
                // several of the payer's own pending top-ups (the signed
                // fields don't include merchant_order_id).
                var alreadyCredited = await IsProviderTransactionAlreadyCreditedAsync(
                    providerTransactionId, transaction.Id, cancellationToken);

                if (alreadyCredited)
                {
                    _logger.LogCritical(
                        "[WalletTopUp] Paymob transaction {ProviderTransactionId} has already credited a different top-up - refusing to credit TopUpId={TopUpId} with it.",
                        providerTransactionId, transaction.Id);
                    return Unit.Value;
                }
            }

            if (transaction.Status == PaymentGatewayTransactionStatus.Failed)
            {
                // Paymob lets the customer retry on the same checkout: an
                // earlier declined attempt (or our own one-hour stale sweep)
                // may have marked this Failed before the successful attempt's
                // callback arrived. That callback is HMAC-verified and its
                // amount matches, so the money really was captured - credit
                // it rather than silently dropping a paid top-up.
                _logger.LogWarning(
                    "[WalletTopUp] A verified success arrived for a top-up previously marked Failed - crediting it. TopUpId={TopUpId}",
                    transaction.Id);
            }

            _logger.LogInformation(
                "[WalletTopUp] Credit started TopUpId={TopUpId} UserId={UserId} Amount={Amount}",
                transaction.Id, transaction.UserId, transaction.Amount);

            var ledgerEntry = await Features.Wallet.Common.WalletLedger.ApplyAsync(
                _unitOfWork,
                transaction.UserId,
                WalletTransactionType.TopUp,
                transaction.Amount,
                "شحن المحفظة عبر بوابة الدفع الإلكتروني (Paymob).",
                referenceId: transaction.Id,
                cancellationToken);

            // Both entities are already tracked (loaded above / inside the
            // ledger), so plain assignments are all EF needs - no Update()
            // call, and no second SaveChangesAsync for WalletTransactionId.
            transaction.Status = PaymentGatewayTransactionStatus.Completed;
            transaction.ProviderTransactionId = providerTransactionId;
            transaction.WalletTransactionId = ledgerEntry.Id;
            transaction.FailureReason = null;

            await NotificationDispatcher.NotifyAsync(
                _unitOfWork,
                transaction.UserId,
                title: "تم شحن المحفظة بنجاح",
                message: $"تم إضافة {transaction.Amount} إلى رصيد محفظتك.",
                type: NotificationType.Payment,
                cancellationToken);

            await ExternalMessageDispatcher.EnqueueAsync(
                _unitOfWork,
                transaction.UserId,
                $"تم شحن محفظتك بنجاح بقيمة {transaction.Amount}. شكرًا لك.",
                cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "[WalletTopUp] Credit completed TopUpId={TopUpId} UserId={UserId} Amount={Amount} NewBalance={NewBalance} WalletTransactionId={WalletTransactionId}",
                transaction.Id, transaction.UserId, transaction.Amount, ledgerEntry.BalanceAfter, ledgerEntry.Id);

            return Unit.Value;
        }
    }
}
