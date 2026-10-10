using System.Security.Claims;
using System.Text;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Contracts.Options;
using Gam3eya.Domain.Entities;
using Gam3eya.Infrastructure.BackgroundJobs;
using Gam3eya.Infrastructure.HealthChecks;
using Gam3eya.Infrastructure.Identity;
using Gam3eya.Infrastructure.Idempotency;
using Gam3eya.Infrastructure.Messaging;
using Gam3eya.Infrastructure.Persistence;
using Gam3eya.Infrastructure.Persistence.Interceptors;
using Gam3eya.Infrastructure.Persistence.Repositories;
using Gam3eya.Infrastructure.PaymentGateway;
using Gam3eya.Infrastructure.PushNotifications;
using Gam3eya.Infrastructure.Receipts;
using Gam3eya.Infrastructure.Reports;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Gam3eya.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddHttpContextAccessor();

        services.AddPersistence(configuration);

        // "ready" tag = checked by /health/ready (see Program.cs) - a
        // load balancer/orchestrator should stop routing traffic here if
        // this fails, but shouldn't restart the process over it (that's
        // what /health/live, which runs no checks at all, is for).
        services.AddHealthChecks()
            .AddCheck<DatabaseHealthCheck>("database", tags: new[] { "ready" })
            .AddCheck<Gam3eya.Infrastructure.HealthChecks.PaymobHealthCheck>("paymob", tags: new[] { "diagnostics" });

        services.AddDistributedCaching(configuration);

        services.AddIdentityServices();

        services.AddJwtAuthentication(configuration);

        services.AddApplicationServices(configuration);

        services.AddHostedService<OverdueInstallmentsBackgroundService>();

        services.AddHostedService<InstallmentDueNotificationsBackgroundService>();

        services.AddHostedService<ExternalMessageDispatcherBackgroundService>();

        // One shared store of "when did each job last finish a sweep" + the watchdog that
        // reads it (and the queues) and logs an alertable Error when something is stuck.
        services.AddSingleton<Gam3eya.Application.Common.Interfaces.IBackgroundJobHeartbeats, BackgroundJobHeartbeats>();
        services.AddHostedService<BackgroundHealthWatchdogBackgroundService>();

        services.AddHostedService<InvitationEmailDispatcherBackgroundService>();

        services.AddHostedService<IdempotencyKeysPurgeBackgroundService>();

        services.AddHostedService<StaleGatewayTransactionsBackgroundService>();

        services.AddHostedService<SubscriptionExpiryBackgroundService>();

        services.AddHostedService<PushNotificationDispatcherBackgroundService>();

        return services;
    }

    // =====================================================
    // Persistence
    // =====================================================

    private static IServiceCollection AddPersistence(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString =
            configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "Connection string 'DefaultConnection' not found.");

        services.AddSingleton<RealtimeNotificationInterceptor>();

        services.AddDbContext<Gam3eyaDbContext>((serviceProvider, options) =>
        {
            options.AddInterceptors(serviceProvider.GetRequiredService<RealtimeNotificationInterceptor>());
            options.UseSqlServer(
                connectionString,
                sqlOptions =>
                {
                    sqlOptions.EnableRetryOnFailure(
                        maxRetryCount: 5,
                        maxRetryDelay: TimeSpan.FromSeconds(10),
                        errorNumbersToAdd: null);
                });
        });

        // Repository & UnitOfWork registration
        services.AddScoped<DbContext>(sp =>
            sp.GetRequiredService<Gam3eyaDbContext>());

        services.AddScoped(typeof(IRepository<>), typeof(Repository<>));

        services.AddScoped<IUnitOfWork, UnitOfWork>();

        return services;
    }

    /// <summary>
    /// Backs <c>IDistributedCache</c> (consumed by
    /// <c>CachingBehaviour</c>) with real Redis when
    /// <c>ConnectionStrings:Redis</c> is configured, or an in-process
    /// fallback otherwise - same "boot even if unconfigured" approach
    /// used for Paymob/Twilio above, so a machine that hasn't set up
    /// Redis yet (a fresh Development checkout, for instance) still
    /// runs correctly. The fallback is single-process and resets on
    /// restart, and - unlike real Redis - isn't shared across multiple
    /// API instances, so a multi-instance deployment must configure
    /// Redis for CachingBehaviour to actually do its job of avoiding
    /// repeated work across requests that land on different instances.
    /// </summary>
    private static IServiceCollection AddDistributedCaching(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var redisConnectionString = configuration.GetConnectionString("Redis");

        if (string.IsNullOrWhiteSpace(redisConnectionString))
        {
            services.AddDistributedMemoryCache();
        }
        else
        {
            services.AddStackExchangeRedisCache(options =>
            {
                options.Configuration = redisConnectionString;
                options.InstanceName = "Gam3eya:";
            });
        }

        return services;
    }

    // =====================================================
    // Identity
    // =====================================================

    private static IServiceCollection AddIdentityServices(
        this IServiceCollection services)
    {
        services
            .AddIdentity<ApplicationUser, ApplicationRole>(options =>
            {
                options.User.RequireUniqueEmail = true;

                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireNonAlphanumeric = false;

                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan =
                    TimeSpan.FromMinutes(15);

                options.SignIn.RequireConfirmedEmail = false;
            })
            .AddEntityFrameworkStores<Gam3eyaDbContext>()
            .AddDefaultTokenProviders();

        return services;
    }

    // =====================================================
    // JWT
    // =====================================================

    private static IServiceCollection AddJwtAuthentication(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var section =
            configuration.GetSection(
                JwtSettings.SectionName);

        services.Configure<JwtSettings>(section);

        var jwtSettings =
            section.Get<JwtSettings>()
            ?? throw new InvalidOperationException(
                $"Configuration section '{JwtSettings.SectionName}' is missing.");

        if (string.IsNullOrWhiteSpace(jwtSettings.SecretKey)
            || jwtSettings.SecretKey.Contains("REPLACE_WITH", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "JWT SecretKey is not configured. Set it via User Secrets or an environment " +
                "variable - see src/Gam3eya.API/SECRETS.md - never leave the appsettings.json placeholder in place.");
        }

        if (string.IsNullOrWhiteSpace(jwtSettings.Issuer))
        {
            throw new InvalidOperationException(
                "JWT Issuer is not configured.");
        }

        if (string.IsNullOrWhiteSpace(jwtSettings.Audience))
        {
            throw new InvalidOperationException(
                "JWT Audience is not configured.");
        }

        services
            .AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme =
                    JwtBearerDefaults.AuthenticationScheme;

                options.DefaultChallengeScheme =
                    JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters =
                    new TokenValidationParameters
                    {
                        ValidateIssuer = true,
                        ValidateAudience = true,
                        ValidateLifetime = true,
                        ValidateIssuerSigningKey = true,

                        ValidIssuer = jwtSettings.Issuer,
                        ValidAudience = jwtSettings.Audience,

                        IssuerSigningKey =
                            new SymmetricSecurityKey(
                                Encoding.UTF8.GetBytes(
                                    jwtSettings.SecretKey)),

                        // A small, deliberate allowance for clock drift
                        // between this server and the client/other
                        // servers verifying the token - was previously
                        // TimeSpan.Zero, which rejects an otherwise-valid
                        // token the instant it expires on a machine whose
                        // clock is even a few seconds ahead.
                        ClockSkew = TimeSpan.FromSeconds(30)
                    };

                options.Events = new JwtBearerEvents
                {
                    // Browsers can't attach an Authorization header to a
                    // WebSocket handshake, so the SignalR client sends the
                    // access token as ?access_token=. Accepted for hub paths
                    // ONLY - on any other route a token in the URL is ignored,
                    // so REST endpoints still require the header. (Because
                    // URLs get logged, Program.cs lowers the log level of the
                    // framework's "Request starting ..." line.)
                    OnMessageReceived = context =>
                    {
                        var accessToken = context.Request.Query["access_token"];

                        if (!string.IsNullOrEmpty(accessToken)
                            && context.HttpContext.Request.Path.StartsWithSegments("/hubs"))
                        {
                            context.Token = accessToken;
                        }

                        return Task.CompletedTask;
                    },

                    // A two-factor challenge token (see
                    // JwtService.GenerateTwoFactorChallengeToken) is signed
                    // with the exact same key/issuer/audience as a real
                    // access token, and JwtSecurityTokenHandler's default
                    // inbound claim mapping turns its "sub" claim into
                    // ClaimTypes.NameIdentifier automatically - so without
                    // this check, it would otherwise authenticate
                    // successfully against every [Authorize] endpoint that
                    // doesn't also require a specific role, letting a
                    // leaked/intercepted challenge token skip the second
                    // factor entirely. It is only ever meant to be read
                    // from a request body by the two dedicated
                    // [AllowAnonymous] endpoints (2fa/verify, 2fa/resend)
                    // via IJwtService.ValidateTwoFactorChallengeToken -
                    // never as a Bearer token on this scheme.
                    OnTokenValidated = context =>
                    {
                        var purpose = context.Principal?.FindFirstValue(
                            JwtService.TwoFactorPurposeClaimType);

                        if (purpose == JwtService.TwoFactorPurpose)
                        {
                            context.Fail("A two-factor challenge token cannot be used as a Bearer access token.");
                        }

                        return Task.CompletedTask;
                    },
                };
            });

        return services;
    }

    // =====================================================
    // Application Services
    // =====================================================

    private static IServiceCollection AddApplicationServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var emailSection =
            configuration.GetSection(
                EmailSettings.SectionName);

        services.Configure<EmailSettings>(
            emailSection);

        var emailSettings =
            emailSection.Get<EmailSettings>()
            ?? throw new InvalidOperationException(
                $"Configuration section '{EmailSettings.SectionName}' is missing.");

        // Not a hard startup failure: EmailService falls back to a
        // link-less email (with a clear warning logged) if this hasn't
        // been configured yet, rather than refusing to boot.
        services.Configure<FrontendSettings>(
            configuration.GetSection(FrontendSettings.SectionName));

        services.AddScoped<IJwtService, JwtService>();

        services.AddScoped<IEmailService, EmailService>();

        services.AddScoped<IRefreshTokenService, RefreshTokenService>();

        services.AddScoped<IAuthSessionService, AuthSessionService>();

        services.AddScoped<ICurrentUserService, CurrentUserService>();

        services.AddScoped<IReceiptPdfService, ReceiptPdfService>();
        services.AddScoped<IReportExportService, ReportExportService>();
        services.AddSingleton<IGroupImportService, Gam3eya.Infrastructure.Imports.GroupImportService>();

        services.AddScoped<IAvatarStorageService, Storage.LocalAvatarStorageService>();

        services.Configure<StorageOptions>(
            configuration.GetSection(StorageOptions.SectionName));

        services.Configure<BackgroundJobsOptions>(
            configuration.GetSection(BackgroundJobsOptions.SectionName));
        services.AddScoped<IKycDocumentStorageService, Kyc.LocalKycDocumentStorageService>();

        services.AddScoped<IIdempotencyService, IdempotencyService>();

        var paymobSection =
            configuration.GetSection(
                PaymobOptions.SectionName);

        services.Configure<PaymobOptions>(paymobSection);

        services.Configure<InstaPaySettings>(
            configuration.GetSection(InstaPaySettings.SectionName));

        // No hard startup failure here (unlike JWT) - a deployment that
        // hasn't set up Paymob yet should still boot; the missing-config
        // check in PaymobPaymentGatewayService.EnsureConfigured() only
        // fails the specific request that tries to actually use it.
        services.AddHttpClient<IPaymentGatewayService, PaymobPaymentGatewayService>((sp, client) =>
        {
            var options = sp.GetRequiredService<IOptions<PaymobOptions>>().Value;
            var baseUrl = string.IsNullOrWhiteSpace(options.BaseUrl)
                ? "https://accept.paymob.com"
                : options.BaseUrl;

            client.BaseAddress = new Uri(baseUrl);
            client.Timeout = TimeSpan.FromSeconds(30);
        });

        // The direct Accept API behind the in-app mobile-wallet and Fawry screens.
        services.AddHttpClient<IPaymobDirectPaymentService, PaymobDirectPaymentService>((sp, client) =>
        {
            var options = sp.GetRequiredService<IOptions<PaymobOptions>>().Value;
            var baseUrl = string.IsNullOrWhiteSpace(options.BaseUrl)
                ? "https://accept.paymob.com"
                : options.BaseUrl;

            client.BaseAddress = new Uri(baseUrl);
            client.Timeout = TimeSpan.FromSeconds(30);
        });

        
        var twilioSection =
            configuration.GetSection(
                TwilioOptions.SectionName);

        services.Configure<TwilioOptions>(twilioSection);

        // Same "boot even if unconfigured" approach as Paymob above - see
        // TwilioMessagingService.SendAsync for the corresponding per-send
        // missing-config check.
        services.AddHttpClient<IMessagingService, TwilioMessagingService>((sp, client) =>
        {
            var options = sp.GetRequiredService<IOptions<TwilioOptions>>().Value;
            var baseUrl = string.IsNullOrWhiteSpace(options.ApiBaseUrl)
                ? "https://api.twilio.com"
                : options.ApiBaseUrl;

            client.BaseAddress = new Uri(baseUrl);
            client.Timeout = TimeSpan.FromSeconds(30);
        });

        services.Configure<VapidSettings>(
            configuration.GetSection(VapidSettings.SectionName));

        // Same "boot even if unconfigured" approach as Paymob/Twilio -
        // see WebPushNotificationService.SendAsync for the corresponding
        // per-send missing-config check.
        services.AddScoped<IPushNotificationService, WebPushNotificationService>();

        // QuestPDF Community license: free for organizations with less than
        // $1M USD annual gross revenue. Must be set once before generating
        // any PDF - see https://www.questpdf.com/license/ before shipping
        // this to a company that doesn't qualify.
        QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

        return services;
    }
}