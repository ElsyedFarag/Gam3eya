using Gam3eya.API.Common;
using Gam3eya.Application.Features.Admin.Commands.AdminCancelUserSubscription;
using Gam3eya.Application.Features.Admin.Commands.AdminSetUserSubscription;
using Gam3eya.Application.Features.Admin.Commands.CreatePlan;
using Gam3eya.Application.Features.Admin.Commands.SetUserActiveStatus;
using Gam3eya.Application.Features.Admin.Commands.UpdatePlan;
using Gam3eya.Application.Features.Admin.Dtos;
using Gam3eya.Application.Features.Admin.Queries.GetAdminAnalytics;
using Gam3eya.Application.Features.Admin.Queries.GetAdminDashboard;
using Gam3eya.Application.Features.Admin.Queries.GetAdminGroups;
using Gam3eya.Application.Features.Admin.Queries.GetAdminPlans;
using Gam3eya.Application.Features.Admin.Queries.GetAdminSubscriptions;
using Gam3eya.Application.Features.Admin.Queries.GetAdminSubscriptionStats;
using Gam3eya.Application.Features.Admin.Queries.GetAdminUserDetail;
using Gam3eya.Application.Features.Admin.Queries.GetAdminUsers;
using Gam3eya.Application.Features.Admin.Queries.GetWalletReconciliationReport;
using Gam3eya.Application.Features.Kyc.Commands.ReviewKycVerification;
using Gam3eya.Application.Features.Kyc.Dtos;
using Gam3eya.Application.Features.Kyc.Queries.GetPendingKycVerifications;
using Gam3eya.Application.Features.Wallet.Commands.ReviewInstaPayTopUp;
using Gam3eya.Application.Features.Wallet.Commands.ReviewWalletWithdrawal;
using Gam3eya.Application.Features.Wallet.Dtos;
using Gam3eya.Application.Features.Wallet.Queries.GetInstaPayTopUpReviews;
using Gam3eya.Application.Features.Wallet.Queries.GetPendingWalletWithdrawals;
using Gam3eya.Contracts.Constants;
using Gam3eya.Contracts.Responses;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gam3eya.API.Controllers
{
    /// <summary>
    /// Platform-wide back-office: dashboard, user accounts, and groups
    /// across every group in the system, regardless of the caller's own
    /// membership. The class-level policy only means "is back-office staff";
    /// EVERY action also carries its own [Authorize(Policy = Permissions.X)]
    /// (enforced by BackOfficeAuthorizationCoverageTests), and each handler
    /// re-checks the same permission via ICurrentUserService.HasPermission.
    /// Which roles hold which permission lives in one place:
    /// Contracts/Constants/StaffAccess.cs. Intended to be consumed by the
    /// separate admin frontend (see /admin in the repo), not the regular
    /// member-facing app.
    /// </summary>
    [Route("api/admin")]
    [Authorize(Policy = Permissions.Staff)]
    public class AdminController : ApiControllerBase
    {
        private readonly IMediator _mediator;

        public AdminController(IMediator mediator)
        {
            _mediator = mediator;
        }

        [HttpGet("dashboard")]
        [Authorize(Policy = Permissions.DashboardView)]
        [ProducesResponseType(typeof(ApiResponse<AdminDashboardResponse>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetDashboard(CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetAdminDashboardQuery(), cancellationToken);
            return Success(result, "Admin dashboard retrieved successfully.");
        }

        /// <summary>
        /// Every Wallet whose cached Balance doesn't match the sum of its
        /// own WalletTransactions ledger - see
        /// GetWalletReconciliationReportQuery's doc comment for what a
        /// non-empty result actually means (it should always be empty).
        /// </summary>
        [HttpGet("wallet/reconciliation")]
        [Authorize(Policy = Permissions.WalletReconcile)]
        [ProducesResponseType(typeof(ApiResponse<WalletReconciliationReport>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetWalletReconciliation(CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetWalletReconciliationReportQuery(), cancellationToken);
            return Success(result, "Wallet reconciliation report generated successfully.");
        }

        [HttpGet("users")]
        [Authorize(Policy = Permissions.UsersView)]
        [ProducesResponseType(typeof(ApiResponse<PaginatedResponse<AdminUserListItem>>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetUsers(
            [FromQuery] AdminUsersQueryParameters parameters,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(
                new GetAdminUsersQuery(parameters.PageNumber, parameters.PageSize, parameters.Search, parameters.IsActive),
                cancellationToken);
            return Success(result, "Users retrieved successfully.");
        }

        [HttpGet("users/{userId:guid}")]
        [Authorize(Policy = Permissions.UsersView)]
        [ProducesResponseType(typeof(ApiResponse<AdminUserDetailResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetUserDetail(Guid userId, CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetAdminUserDetailQuery(userId), cancellationToken);
            return Success(result, "User detail retrieved successfully.");
        }

        public record SetUserActiveStatusBody(bool IsActive);

        [HttpPatch("users/{userId:guid}/status")]
        [Authorize(Policy = Permissions.UsersManage)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> SetUserActiveStatus(
            Guid userId,
            [FromBody] SetUserActiveStatusBody body,
            CancellationToken cancellationToken)
        {
            await _mediator.Send(new SetUserActiveStatusCommand(userId, body.IsActive), cancellationToken);
            return Success(
                          body.IsActive ? "تم تفعيل الحساب." : "تم تعطيل الحساب.",
                          StatusCodes.Status200OK);
        }

        [HttpGet("groups")]
        [Authorize(Policy = Permissions.GroupsView)]
        [ProducesResponseType(typeof(ApiResponse<PaginatedResponse<AdminGroupListItem>>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetGroups(
            [FromQuery] AdminGroupsQueryParameters parameters,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(
                new GetAdminGroupsQuery(parameters.PageNumber, parameters.PageSize, parameters.Search, parameters.Status),
                cancellationToken);
            return Success(result, "Groups retrieved successfully.");
        }

        // ---- Subscription management ----
        // Everything below is read-only for a plain Admin (dashboard-level
        // visibility) but mutations (creating/editing plans, and directly
        // touching a specific user's subscription) require SuperAdmin -
        // enforced inside each handler, same defense-in-depth pattern as
        // SetUserActiveStatus's Admin-vs-SuperAdmin split above.

        [HttpGet("plans")]
        [Authorize(Policy = Permissions.PlansView)]
        [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<AdminPlanListItem>>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetAdminPlans(CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetAdminPlansQuery(), cancellationToken);
            return Success(result, "Plans retrieved successfully.");
        }

        [HttpPost("plans")]
        [Authorize(Policy = Permissions.PlansManage)]
        [ProducesResponseType(typeof(ApiResponse<AdminPlanListItem>), StatusCodes.Status201Created)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> CreatePlan(
            [FromBody] AdminCreatePlanRequest request,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new CreatePlanCommand(request), cancellationToken);
            return CreatedResponse(result, "تم إنشاء الباقة بنجاح.");
        }

        [HttpPut("plans/{planId:guid}")]
        [Authorize(Policy = Permissions.PlansManage)]
        [ProducesResponseType(typeof(ApiResponse<AdminPlanListItem>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> UpdatePlan(
            Guid planId,
            [FromBody] AdminUpdatePlanRequest request,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new UpdatePlanCommand(planId, request), cancellationToken);
            return Success(result, "تم تحديث الباقة بنجاح.");
        }

        /// <summary>
        /// Growth (users, groups, money collected per month), paid-subscription churn,
        /// and per-group collection performance for the admin analytics screen.
        /// </summary>
        [HttpGet("analytics")]
        [Authorize(Policy = Permissions.AnalyticsView)]
        [ProducesResponseType(typeof(ApiResponse<AdminAnalyticsResponse>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetAnalytics([FromQuery] int months = 12, CancellationToken cancellationToken = default)
        {
            var result = await _mediator.Send(new GetAdminAnalyticsQuery(months), cancellationToken);
            return Success(result, "Analytics retrieved successfully.");
        }

        [HttpGet("subscriptions/stats")]
        [Authorize(Policy = Permissions.SubscriptionsView)]
        [ProducesResponseType(typeof(ApiResponse<AdminSubscriptionStatsResponse>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetSubscriptionStats(CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetAdminSubscriptionStatsQuery(), cancellationToken);
            return Success(result, "Subscription stats retrieved successfully.");
        }

        [HttpGet("subscriptions")]
        [Authorize(Policy = Permissions.SubscriptionsView)]
        [ProducesResponseType(typeof(ApiResponse<PaginatedResponse<AdminSubscriptionListItem>>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetSubscriptions(
            [FromQuery] AdminSubscriptionsQueryParameters parameters,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(
                new GetAdminSubscriptionsQuery(
                    parameters.PageNumber,
                    parameters.PageSize,
                    parameters.Search,
                    parameters.PlanId,
                    parameters.Status),
                cancellationToken);
            return Success(result, "Subscriptions retrieved successfully.");
        }

        [HttpPut("subscriptions/{userId:guid}")]
        [Authorize(Policy = Permissions.SubscriptionsManage)]
        [ProducesResponseType(typeof(ApiResponse<AdminSubscriptionListItem>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> SetUserSubscription(
            Guid userId,
            [FromBody] AdminSetUserSubscriptionRequest request,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new AdminSetUserSubscriptionCommand(userId, request), cancellationToken);
            return Success(result, "تم تحديث اشتراك المستخدم بنجاح.");
        }

        [HttpPost("subscriptions/{userId:guid}/cancel")]
        [Authorize(Policy = Permissions.SubscriptionsManage)]
        [ProducesResponseType(typeof(ApiResponse<AdminSubscriptionListItem>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> CancelUserSubscription(Guid userId, CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new AdminCancelUserSubscriptionCommand(userId), cancellationToken);
            return Success(result, "تم إلغاء اشتراك المستخدم بنجاح.");
        }

        /// <summary>Defaults to the Pending review queue - pass ?status= to browse Approved/Rejected history instead.</summary>
        [HttpGet("kyc")]
        [Authorize(Policy = Permissions.KycReview)]
        [ProducesResponseType(typeof(ApiResponse<PaginatedResponse<AdminKycVerificationListItem>>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetKycVerifications(
            [FromQuery] int pageNumber,
            [FromQuery] int pageSize,
            [FromQuery] KycStatus? status,
            CancellationToken cancellationToken)
        {
            var query = new GetPendingKycVerificationsQuery(
                pageNumber <= 0 ? 1 : pageNumber,
                pageSize <= 0 ? 20 : pageSize,
                status ?? KycStatus.Pending);

            var result = await _mediator.Send(query, cancellationToken);
            return Success(result, "KYC submissions retrieved successfully.");
        }

        [HttpPost("kyc/{verificationId:guid}/review")]
        [Authorize(Policy = Permissions.KycReview)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> ReviewKycVerification(
            Guid verificationId,
            [FromBody] ApprovalReviewRequest request,
            CancellationToken cancellationToken)
        {
            await _mediator.Send(
                new ReviewKycVerificationCommand(verificationId, request.Approved, request.RejectionReason),
                cancellationToken);

            return Success(message: request.Approved ? "تم قبول توثيق الهوية." : "تم رفض توثيق الهوية.");
        }

        /// <summary>Defaults to the Pending review queue - pass ?status= to browse Completed/Rejected history instead.</summary>
        [HttpGet("wallet/withdrawals")]
        [Authorize(Policy = Permissions.WalletReview)]
        [ProducesResponseType(typeof(ApiResponse<PaginatedResponse<AdminWalletWithdrawalListItem>>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetWalletWithdrawals(
            [FromQuery] int pageNumber,
            [FromQuery] int pageSize,
            [FromQuery] WalletWithdrawalStatus? status,
            CancellationToken cancellationToken)
        {
            var query = new GetPendingWalletWithdrawalsQuery(
                pageNumber <= 0 ? 1 : pageNumber,
                pageSize <= 0 ? 20 : pageSize,
                status ?? WalletWithdrawalStatus.Pending);

            var result = await _mediator.Send(query, cancellationToken);
            return Success(result, "Wallet withdrawal requests retrieved successfully.");
        }

        [HttpPost("wallet/withdrawals/{withdrawalId:guid}/review")]
        [Authorize(Policy = Permissions.WalletReview)]
        [Idempotent]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> ReviewWalletWithdrawal(
            Guid withdrawalId,
            [FromBody] ApprovalReviewRequest request,
            CancellationToken cancellationToken)
        {
            await _mediator.Send(
                new ReviewWalletWithdrawalCommand(withdrawalId, request.Approved, request.RejectionReason),
                cancellationToken);

            return Success(message: request.Approved ? "تم تأكيد تنفيذ السحب." : "تم رفض طلب السحب.");
        }

        /// <summary>Manual InstaPay top-ups. Defaults to the ones waiting for verification - pass ?status= for history.</summary>
        [HttpGet("wallet/top-ups/instapay")]
        [Authorize(Policy = Permissions.WalletReview)]
        [ProducesResponseType(typeof(ApiResponse<PaginatedResponse<AdminInstaPayTopUpListItem>>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetInstaPayTopUps(
            [FromQuery] int pageNumber,
            [FromQuery] int pageSize,
            [FromQuery] PaymentGatewayTransactionStatus? status,
            CancellationToken cancellationToken)
        {
            var query = new GetInstaPayTopUpReviewsQuery(
                pageNumber <= 0 ? 1 : pageNumber,
                pageSize <= 0 ? 20 : pageSize,
                status ?? PaymentGatewayTransactionStatus.UnderReview);

            var result = await _mediator.Send(query, cancellationToken);
            return Success(result, "InstaPay top-ups retrieved successfully.");
        }

        /// <summary>Approve = the transfer was seen arriving, so the wallet is credited; reject = nothing is credited.</summary>
        [HttpPost("wallet/top-ups/{topUpId:guid}/review")]
        [Authorize(Policy = Permissions.WalletReview)]
        [Idempotent]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> ReviewInstaPayTopUp(
            Guid topUpId,
            [FromBody] ApprovalReviewRequest request,
            CancellationToken cancellationToken)
        {
            await _mediator.Send(
                new ReviewInstaPayTopUpCommand(topUpId, request.Approved, request.RejectionReason),
                cancellationToken);

            return Success(message: request.Approved ? "تم تأكيد التحويل وشحن المحفظة." : "تم رفض طلب الشحن.");
        }
    }

    /// <summary>Shared request body shape for the two admin "approve or reject with a reason" endpoints above (KYC and wallet withdrawals) - same fields, no reason to duplicate the record.</summary>
    public record ApprovalReviewRequest(bool Approved, string? RejectionReason);
}
