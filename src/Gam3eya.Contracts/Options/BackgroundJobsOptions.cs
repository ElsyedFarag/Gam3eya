namespace Gam3eya.Contracts.Options;

/// <summary>
/// Polling intervals for the background sweep/dispatch jobs in
/// Gam3eya.Infrastructure.BackgroundJobs. Every default here matches the
/// value each job was hardcoded to before this existed, so leaving this
/// section out of appsettings entirely changes nothing - this only adds
/// the *option* to tune a job's cadence per environment (e.g. a much
/// shorter interval while testing something manually, or a longer one to
/// reduce load) without a code change and redeploy.
/// </summary>
public class BackgroundJobsOptions
{
    public const string SectionName = "BackgroundJobs";

    public JobSchedule ExternalMessageDispatcher { get; set; } = new(TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(15));

    public JobSchedule InvitationEmailDispatcher { get; set; } = new(TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(20));

    public JobSchedule IdempotencyKeysPurge { get; set; } = new(TimeSpan.FromHours(6), TimeSpan.FromMinutes(2));

    public JobSchedule InstallmentDueNotifications { get; set; } = new(TimeSpan.FromHours(1), TimeSpan.FromSeconds(45));

    public JobSchedule OverdueInstallments { get; set; } = new(TimeSpan.FromHours(1), TimeSpan.FromSeconds(30));

    // No InitialDelay here (defaults to TimeSpan.Zero, matching the
    // dispatcher's current immediate-first-run behavior) - unlike every
    // other job here, PushNotificationDispatcherBackgroundService never
    // waited before its first tick, and this keeps it that way unless the
    // user explicitly configures otherwise.
    public JobSchedule PushNotificationDispatcher { get; set; } = new(TimeSpan.FromSeconds(30), TimeSpan.Zero);

    public JobSchedule StaleGatewayTransactions { get; set; } = new(TimeSpan.FromMinutes(30), TimeSpan.FromMinutes(1));

    public JobSchedule SubscriptionExpiry { get; set; } = new(TimeSpan.FromHours(1), TimeSpan.FromSeconds(60));

    /// <summary>Thresholds for the background-health watchdog (see BackgroundHealthWatchdogBackgroundService).</summary>
    public WatchdogSettings Watchdog { get; set; } = new();

    public class WatchdogSettings
    {
        /// <summary>How often the watchdog looks. It only reads; cheap enough for minutes.</summary>
        public TimeSpan Interval { get; set; } = TimeSpan.FromMinutes(5);

        public TimeSpan InitialDelay { get; set; } = TimeSpan.FromMinutes(3);

        /// <summary>Don't re-alert the SAME problem more often than this; a fixed-then-recurring problem alerts again.</summary>
        public TimeSpan AlertCooldown { get; set; } = TimeSpan.FromHours(6);

        /// <summary>A queued email/WhatsApp/SMS/push still Pending after this long means the dispatcher is stuck or the provider is down.</summary>
        public int OutboxBacklogMinutes { get; set; } = 15;

        /// <summary>Messages that gave up (status Failed) within this window count as "recent failures".</summary>
        public int FailedLookbackMinutes { get; set; } = 60;

        /// <summary>Wallet withdrawal requests waiting for a human review longer than this.</summary>
        public int WithdrawalReviewHours { get; set; } = 24;

        /// <summary>InstaPay top-ups waiting for a human review longer than this.</summary>
        public int TopUpReviewHours { get; set; } = 24;

        /// <summary>A job is "stalled" when it hasn't completed a sweep for Interval x this factor.</summary>
        public int StalledJobFactor { get; set; } = 3;
    }

    public class JobSchedule
    {
        // Parameterless constructor for configuration binding; the
        // (Interval, InitialDelay) constructor is what gives each property
        // above its default above without repeating "= new()" plus two
        // separate property assignments seven times over.
        public JobSchedule()
        {
        }

        public JobSchedule(TimeSpan interval, TimeSpan initialDelay)
        {
            Interval = interval;
            InitialDelay = initialDelay;
        }

        public TimeSpan Interval { get; set; }

        public TimeSpan InitialDelay { get; set; }
    }
}
