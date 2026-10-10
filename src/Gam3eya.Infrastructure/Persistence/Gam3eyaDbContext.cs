using Gam3eya.Domain.Common;
using Gam3eya.Domain.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace Gam3eya.Infrastructure.Persistence;

public class Gam3eyaDbContext
    : IdentityDbContext<ApplicationUser, ApplicationRole, Guid>
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public Gam3eyaDbContext(
        DbContextOptions<Gam3eyaDbContext> options,
        IHttpContextAccessor httpContextAccessor)
        : base(options)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public DbSet<Group> Groups => Set<Group>();
    public DbSet<GroupMember> GroupMembers => Set<GroupMember>();
    public DbSet<GroupCycle> GroupCycles => Set<GroupCycle>();
    public DbSet<Installment> Installments => Set<Installment>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<PaymentAllocation> PaymentAllocations => Set<PaymentAllocation>();
    public DbSet<Payout> Payouts => Set<Payout>();
    public DbSet<PayoutGatewayTransaction> PayoutGatewayTransactions => Set<PayoutGatewayTransaction>();
    public DbSet<PaymentGatewayTransaction> PaymentGatewayTransactions => Set<PaymentGatewayTransaction>();
    public DbSet<CashPaymentRequest> CashPaymentRequests => Set<CashPaymentRequest>();
    public DbSet<ExternalMessage> ExternalMessages => Set<ExternalMessage>();
    public DbSet<PushSubscription> PushSubscriptions => Set<PushSubscription>();
    public DbSet<PushNotificationOutbox> PushNotificationOutboxEntries => Set<PushNotificationOutbox>();
    public DbSet<KycVerification> KycVerifications => Set<KycVerification>();
    public DbSet<Wallet> Wallets => Set<Wallet>();
    public DbSet<WalletTransaction> WalletTransactions => Set<WalletTransaction>();
    public DbSet<WalletTopUpTransaction> WalletTopUpTransactions => Set<WalletTopUpTransaction>();
    public DbSet<WalletWithdrawalRequest> WalletWithdrawalRequests => Set<WalletWithdrawalRequest>();
    public DbSet<Guarantor> Guarantors => Set<Guarantor>();
    public DbSet<Invitation> Invitations => Set<Invitation>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<IdempotencyKey> IdempotencyKeys => Set<IdempotencyKey>();
    public DbSet<Plan> Plans => Set<Plan>();
    public DbSet<FeatureFlag> FeatureFlags => Set<FeatureFlag>();
    public DbSet<InvitationEmailOutbox> InvitationEmailOutboxes => Set<InvitationEmailOutbox>();
    public DbSet<Subscription> Subscriptions => Set<Subscription>();
    public DbSet<SubscriptionPaymentTransaction> SubscriptionPaymentTransactions => Set<SubscriptionPaymentTransaction>();
    public DbSet<SupportTicket> SupportTickets => Set<SupportTicket>();
    public DbSet<SupportTicketMessage> SupportTicketMessages => Set<SupportTicketMessage>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.ApplyConfigurationsFromAssembly(
            typeof(Gam3eyaDbContext).Assembly);

        builder.Entity<ApplicationUser>().ToTable("Users");
        builder.Entity<ApplicationRole>().ToTable("Roles");
        builder.Entity<IdentityUserRole<Guid>>().ToTable("UserRoles");
        builder.Entity<IdentityUserClaim<Guid>>().ToTable("UserClaims");
        builder.Entity<IdentityUserLogin<Guid>>().ToTable("UserLogins");
        builder.Entity<IdentityRoleClaim<Guid>>().ToTable("RoleClaims");
        builder.Entity<IdentityUserToken<Guid>>().ToTable("UserTokens");
        // Soft Delete Filters
        builder.Entity<Group>()
            .HasQueryFilter(x => !x.IsDeleted);

        builder.Entity<GroupMember>()
            .HasQueryFilter(x => !x.IsDeleted);

        builder.Entity<GroupCycle>()
            .HasQueryFilter(x => !x.IsDeleted);

        builder.Entity<Installment>()
            .HasQueryFilter(x => !x.IsDeleted);

        builder.Entity<Payment>()
            .HasQueryFilter(x => !x.IsDeleted);

        builder.Entity<PaymentAllocation>()
            .HasQueryFilter(x => !x.IsDeleted);

        builder.Entity<Payout>()
            .HasQueryFilter(x => !x.IsDeleted);

        builder.Entity<CashPaymentRequest>()
            .HasQueryFilter(x => !x.IsDeleted);

        builder.Entity<Invitation>()
            .HasQueryFilter(x => !x.IsDeleted);

        builder.Entity<Notification>()
            .HasQueryFilter(x => !x.IsDeleted);

        builder.Entity<AuditLog>()
            .HasQueryFilter(x => !x.IsDeleted);

        builder.Entity<Plan>()
            .HasQueryFilter(x => !x.IsDeleted);

        builder.Entity<Subscription>()
            .HasQueryFilter(x => !x.IsDeleted);

        builder.Entity<SubscriptionPaymentTransaction>()
            .HasQueryFilter(x => !x.IsDeleted);

        // These three don't have their own IsDeleted flag toggled anywhere
        // today, but each has a *required* navigation to an entity that
        // does have a soft-delete filter above (Group, Group, Payout
        // respectively) - without a matching filter here, EF Core warns at
        // model-build time that a soft-deleted Group/Payout's filter
        // "will not be applied" to these, meaning a Guarantor/gateway
        // transaction row could still surface via a direct query or an
        // Include even after its parent Group/Payout was soft-deleted.
        // Mirroring the parent's filter through the required navigation
        // closes that gap and silences the warning, and is also the
        // behavior that makes sense once Group/Payout soft-delete is ever
        // actually exercised (nothing in this app currently sets
        // IsDeleted=true on either) - a soft-deleted group's guarantors or
        // payment history shouldn't remain independently queryable.
        builder.Entity<Guarantor>()
            .HasQueryFilter(x => !x.Group.IsDeleted);

        builder.Entity<PaymentGatewayTransaction>()
            .HasQueryFilter(x => !x.Group.IsDeleted);

        builder.Entity<PayoutGatewayTransaction>()
            .HasQueryFilter(x => !x.Payout.IsDeleted);
    }

    public override async Task<int> SaveChangesAsync(
        CancellationToken cancellationToken = default)
    {
        var currentUserId = GetCurrentUserId();
        var now = DateTime.UtcNow;

        var entries = ChangeTracker
            .Entries<BaseAuditableEntity>()
            .Where(e =>
                e.State == EntityState.Added ||
                e.State == EntityState.Modified);

        foreach (var entry in entries)
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAt = now;
                entry.Entity.CreatedBy = currentUserId;
            }

            entry.Entity.UpdatedAt = now;
            entry.Entity.UpdatedBy = currentUserId;
        }

        return await base.SaveChangesAsync(cancellationToken);
    }

    private string? GetCurrentUserId()
    {
        return _httpContextAccessor.HttpContext?
            .User
            .FindFirstValue(ClaimTypes.NameIdentifier);
    }
}