using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;

namespace Gam3eya.Application.Features.FeatureFlags.Common;

/// <summary>
/// Emergency "pause" switches for the money-moving entry points - the in-app
/// answer to "something is wrong with the balances, stop money moving NOW"
/// without taking the whole site down (see INCIDENT_RUNBOOK.md).
///
/// They are ordinary feature flags with inverted meaning: a flag that does not
/// exist, or exists but is switched off, means "not paused". Turning one ON at
/// 100% pauses that action for everyone. That keeps the safe state the default
/// and makes creating the flag row itself harmless (new flags start off).
///
/// Deliberately NOT gated, because the money has already moved and must be
/// recorded: the Paymob webhook, refunds from a REJECTED withdrawal, and
/// reading balances/history.
/// </summary>
public static class EmergencyControls
{
    public const string PauseWithdrawals = "pause-withdrawals";
    public const string PauseTopUps = "pause-topups";
    public const string PauseWalletPayments = "pause-wallet-payments";

    public static readonly IReadOnlyList<(string Key, string Title, string Description)> All = new[]
    {
        (PauseWithdrawals, "إيقاف السحب", "يمنع طلبات السحب الجديدة والموافقة على الطلبات المعلّقة (الرفض والاسترداد يفضلوا شغالين)."),
        (PauseTopUps, "إيقاف الشحن", "يمنع بدء أي عملية شحن جديدة للمحفظة (كل الوسائل). عمليات الدفع الجارية بتتسجل عادي."),
        (PauseWalletPayments, "إيقاف الدفع من المحفظة", "يمنع دفع الأقساط من رصيد المحفظة."),
    };

    /// <summary>Throws a 409 with a clear message when the given switch is ON.</summary>
    public static async Task EnsureNotPausedAsync(
        this IFeatureFlagService flags,
        string pauseKey,
        string message,
        CancellationToken cancellationToken)
    {
        if (await flags.IsEnabledAsync(pauseKey, defaultValue: false, cancellationToken))
        {
            throw new ConflictException(message);
        }
    }
}
