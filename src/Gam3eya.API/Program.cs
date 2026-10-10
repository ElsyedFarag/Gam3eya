using System.Reflection;
using System.Threading.RateLimiting;
using Gam3eya.API.Common;
using Gam3eya.API.Conventions;
using Gam3eya.API.Hubs;
using Gam3eya.API.Middleware;
using Gam3eya.Application;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Contracts.Constants;
using Gam3eya.Infrastructure;
using Gam3eya.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

const string CorsPolicyName = "Gam3eyaCorsPolicy";

// Persists Data Protection keys to a folder outside the deployed
// application folder when Storage:DataProtectionKeysPath is configured
// (strongly recommended in Production on runasp.net - see StorageOptions
// and SECRETS.md). Left unset, ASP.NET Core's own default applies, which
// is what silently broke password-reset/email-confirmation links after
// every redeploy (each deploy got a fresh, unrelated key ring). This
// alone doesn't require encrypting the keys at rest with a certificate -
// that's a further hardening step, not something this fix depends on.
var dataProtectionKeysPath = builder.Configuration[$"{Gam3eya.Contracts.Options.StorageOptions.SectionName}:DataProtectionKeysPath"];
var dataProtectionBuilder = builder.Services.AddDataProtection()
    .SetApplicationName("Gam3eya");

if (!string.IsNullOrWhiteSpace(dataProtectionKeysPath))
{
    Directory.CreateDirectory(dataProtectionKeysPath);
    dataProtectionBuilder.PersistKeysToFileSystem(new DirectoryInfo(dataProtectionKeysPath));
}
else if (!builder.Environment.IsDevelopment() && !builder.Environment.IsEnvironment("Testing"))
{
    // Fail loudly in the log (not a startup crash - this is recoverable
    // and shouldn't take the whole API down) rather than silently
    // inheriting a framework default that is known not to survive a
    // redeploy on this host.
    Console.Error.WriteLine(
        "[Startup WARNING] Storage:DataProtectionKeysPath is not configured. " +
        "Data Protection keys will use the framework default location, which does " +
        "NOT survive a redeploy on runasp.net - every password-reset/email-confirmation " +
        "link issued before the next deploy will stop working. See SECRETS.md.");
}

// Structured logging (Serilog). Request logging below only ever records
// method/path/status/elapsed-time - never headers or bodies - so
// Authorization headers, JWTs and refresh tokens never end up in the
// logs. Business-event logging (e.g. inside handlers) must follow the
// same rule: log identifiers, never secrets or tokens.
builder.Host.UseSerilog((context, services, configuration) =>
{
    // Explicit outputTemplate (rather than each sink's bare default) so
    // the CorrelationId pushed into LogContext by the middleware further
    // below actually appears in every log line - Serilog's default
    // console/file templates only print {Message}/{Exception}, not
    // arbitrary enriched properties, so without this the enrichment would
    // silently do nothing visible.
    const string outputTemplate =
        "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] " +
        "{CorrelationId} {Message:lj}{NewLine}{Exception}";

    configuration
        .ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services)
        // The SignalR client passes its access token in the URL query
        // (?access_token=...), and this framework line logs the full URL at
        // Information. Raising it to Warning keeps tokens out of the logs;
        // UseSerilogRequestLogging below still records every request, but
        // with the path only.
        .MinimumLevel.Override("Microsoft.AspNetCore.Hosting.Diagnostics", Serilog.Events.LogEventLevel.Warning)
        .Enrich.FromLogContext()
        .WriteTo.Console(outputTemplate: outputTemplate)
        .WriteTo.File(
            "logs/gam3eya-.log",
            rollingInterval: RollingInterval.Day,
            retainedFileCountLimit: 14,
            outputTemplate: outputTemplate);

    // Central error monitoring. Off unless Sentry:Dsn is set (local dev,
    // tests, and any deployment that hasn't opted in send nothing).
    //
    // Only Error+ log events become Sentry issues - and every genuinely
    // unexpected exception already is one, because
    // ExceptionHandlingMiddleware logs those at Error (expected 4xx-style
    // exceptions are logged at Warning and stay out of Sentry).
    //
    // SendDefaultPii stays false: no IPs, cookies, or user identity are
    // attached automatically. BeforeSend additionally strips request
    // bodies/headers/query strings, since those can carry passwords, JWTs,
    // refresh tokens and OTP codes - the same "log identifiers, never
    // secrets" rule as the logging comment above.
    var sentryDsn = context.Configuration["Sentry:Dsn"];
    if (!string.IsNullOrWhiteSpace(sentryDsn))
    {
        configuration.WriteTo.Sentry(options =>
        {
            options.Dsn = sentryDsn;
            options.Environment = context.Configuration["Sentry:Environment"]
                ?? context.HostingEnvironment.EnvironmentName;
            options.Release = context.Configuration["Sentry:Release"];
            options.MinimumEventLevel = Serilog.Events.LogEventLevel.Error;
            options.MinimumBreadcrumbLevel = Serilog.Events.LogEventLevel.Information;
            options.SendDefaultPii = false;
            options.TracesSampleRate = double.TryParse(
                context.Configuration["Sentry:TracesSampleRate"],
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture,
                out var rate) ? rate : 0.0;
            options.SetBeforeSend(sentryEvent =>
            {
                if (sentryEvent.Request is { } request)
                {
                    request.Data = null;
                    request.Cookies = null;
                    request.QueryString = null;
                    request.Headers.Clear();
                }

                // Tag + group background-job alerts ("[BackgroundJob:...]") - see the class doc.
                return Gam3eya.API.Monitoring.BackgroundJobSentryEnricher.Enrich(sentryEvent);
            });
        });
    }
});

// The frontend sends/receives enums as their string names (e.g. "Monthly",
// "EGP") - not as raw integers - so every enum property (Frequency,
// Currency, GroupStatus, PaymentMethod, ...) needs to serialize/deserialize
// as a string. Without this converter, System.Text.Json falls back to its
// default integer representation, and any request body containing an enum
// name fails model binding with a 400 Bad Request.
// Real-time notifications. Single API instance: connections live in this
// process's memory. Running several instances behind a load balancer needs a
// shared backplane (Redis) so a push raised on instance A reaches a user
// connected to instance B - see REALTIME.md.
builder.Services.AddSignalR();

// One authorization policy per back-office permission, built from the single
// role-to-permission table in Contracts/Constants/StaffAccess.cs. Controllers
// say [Authorize(Policy = Permissions.X)]; adding a role or moving a
// permission never touches a controller.
var authorization = builder.Services.AddAuthorizationBuilder();
foreach (var permission in Permissions.All)
{
    authorization.AddPolicy(permission, policy => policy.RequireRole(StaffAccess.RolesWith(permission)));
}
builder.Services.AddSingleton<IRealtimeNotificationPublisher, SignalRNotificationPublisher>();

builder.Services.AddControllers(options =>
    {
        // Rewrites every "api/..." route to "api/v1/..." - see the
        // convention's own doc comment for why this exists and what else
        // had to change alongside it.
        options.Conventions.Add(new ApiVersionRouteConvention());
    })
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(
            new System.Text.Json.Serialization.JsonStringEnumConverter());
    });

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddCors(options =>
{
    options.AddPolicy(CorsPolicyName, policy =>
    {
        var allowedOrigins =
            builder.Configuration
                .GetSection("Cors:AllowedOrigins")
                .Get<string[]>()
            ?? Array.Empty<string>();

        policy
            .WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            // Content-Disposition isn't one of the handful of headers
            // browsers expose to JS by default on a cross-origin
            // response - without this, GetMyDataExport's suggested file
            // name (see UsersController) is invisible to
            // downloadMyDataExport() on the frontend, which would
            // silently fall back to a generic name instead.
            .WithExposedHeaders("Content-Disposition", "X-Export-Truncated", "X-Export-Row-Count");
    });
});

// Rate limiting: a modest global per-client budget, plus a tighter
// per-IP budget on Auth endpoints (register/login/refresh/reset-password)
// where brute-force/credential-stuffing actually happens.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
    {
        var partitionKey = httpContext.User.Identity?.IsAuthenticated == true
            ? httpContext.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                ?? httpContext.Connection.RemoteIpAddress?.ToString()
                ?? "anonymous"
            : httpContext.Connection.RemoteIpAddress?.ToString() ?? "anonymous";

        return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 120,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
        });
    });

    options.AddPolicy(RateLimiting.AuthPolicy, httpContext =>
    {
        var partitionKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "anonymous";

        return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
        });
    });

    // Payment-initiation endpoints (Paymob gateway initiate, wallet
    // top-up/pay-installment) aren't credential-stuffing targets the way
    // /auth/login is, but they're each an outbound call to Paymob and,
    // for wallet top-up/pay-installment, a state-changing balance
    // operation - a scripted burst of "initiate" calls could otherwise
    // hammer Paymob's API (risking Paymob's own rate limits/temporary
    // blocks against this merchant account) or spam a member with
    // duplicate pending transactions faster than the Idempotency-Key
    // window naturally prevents. Partitioned per authenticated user
    // (falling back to IP only for the rare case a request reaches this
    // policy unauthenticated) since this only ever runs behind
    // [Authorize].
    options.AddPolicy(RateLimiting.PaymentInitiationPolicy, httpContext =>
    {
        var partitionKey = httpContext.User.Identity?.IsAuthenticated == true
            ? httpContext.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                ?? httpContext.Connection.RemoteIpAddress?.ToString()
                ?? "anonymous"
            : httpContext.Connection.RemoteIpAddress?.ToString() ?? "anonymous";

        return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 15,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
        });
    });

    // Support ticket creation / replies: per authenticated user, same
    // partitioning as the payment-initiation policy above.
    options.AddPolicy(RateLimiting.SupportPolicy, httpContext =>
    {
        var partitionKey = httpContext.User.Identity?.IsAuthenticated == true
            ? httpContext.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                ?? httpContext.Connection.RemoteIpAddress?.ToString()
                ?? "anonymous"
            : httpContext.Connection.RemoteIpAddress?.ToString() ?? "anonymous";

        return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 20,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
        });
    });
});

builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Gam3eya API",
        Version = "v1",
        Description = "Gam3eya Association Management API"
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description =
            "Enter your JWT token. Example: Bearer eyJhbGciOiJIUzI1NiIs..."
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });

    // Pulls in every /// <summary> written on controllers/actions
    // (GenerateDocumentationFile is enabled in the .csproj) so Swagger UI
    // shows real endpoint descriptions instead of just method signatures.
    var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
    var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
    if (File.Exists(xmlPath))
    {
        options.IncludeXmlComments(xmlPath, includeControllerXmlComments: true);
    }
});

var app = builder.Build();

// Fail fast, with a clear message, rather than starting up "successfully"
// on a Production configuration that would silently make the whole
// deployment insecure or broken - the placeholder value
// ("REPLACE_WITH_USER_SECRETS_OR_ENV_VAR") is the literal string checked
// into appsettings.json (see SECRETS.md), so an operator who forgets to
// override it via User Secrets/environment variables/hosting panel gets
// an immediate, specific startup error instead of a JWT signing key (or a
// database) that either doesn't work at all or - worse - "works" with a
// key/connection string everyone with repo access already knows.
// Deliberately narrow: only settings whose absence is either an outright
// crash (DB connection string) or a severe, silent security hole (JWT
// key) fail startup here. Paymob keys/integration ids are checked above
// via PaymobConfigurationDiagnostics as warnings, not failures, because a
// misconfigured payment gateway breaks payments, not every request.
if (!app.Environment.IsDevelopment() && !app.Environment.IsEnvironment("Testing"))
{
    const string placeholder = "REPLACE_WITH_USER_SECRETS_OR_ENV_VAR";

    var requiredSettings = new (string ConfigKey, string Description)[]
    {
        ("ConnectionStrings:DefaultConnection", "database connection string"),
        ("JwtSettings:SecretKey", "JWT signing key"),
    };

    var missing = requiredSettings
        .Where(s =>
        {
            var value = app.Configuration[s.ConfigKey];
            return string.IsNullOrWhiteSpace(value) || value == placeholder;
        })
        .Select(s => $"{s.ConfigKey} ({s.Description})")
        .ToList();

    if (missing.Count > 0)
    {
        throw new InvalidOperationException(
            "Startup configuration check failed - the following required settings are " +
            $"missing or still have their placeholder value: {string.Join(", ", missing)}. " +
            "Set them via User Secrets, environment variables, or your hosting panel's " +
            "configuration - see SECRETS.md. Refusing to start rather than run with an " +
            "insecure or non-functional configuration.");
    }
}

// Secret-free summary of the Paymob configuration that is actually in effect (which integration ids,
// test/live key mode, key fingerprint) plus any problem provable from configuration alone - the first
// thing to read when Paymob answers "Integration ID/Name does not exist". Never allowed to stop startup.
try
{
    Gam3eya.Infrastructure.PaymentGateway.PaymobConfigurationDiagnostics.LogEffectiveConfiguration(
        app.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<Gam3eya.Contracts.Options.PaymobOptions>>().Value,
        app.Logger);
}
catch (Exception ex)
{
    app.Logger.LogWarning(ex, "[Paymob] Could not log the effective Paymob configuration.");
}

using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<Gam3eyaDbContext>();

    // The "Testing" environment is set by CustomWebApplicationFactory in
    // Gam3eya.IntegrationTests, which swaps this DbContext onto EF Core's
    // InMemory provider - and InMemory has no concept of migrations
    // (Database.MigrateAsync throws NotSupportedException on it). Every
    // other environment (Development/Staging/Production) keeps using real
    // SQL Server migrations exactly as before.
    if (app.Environment.IsEnvironment("Testing"))
    {
        await dbContext.Database.EnsureCreatedAsync();
    }
    else
    {
        await dbContext.Database.MigrateAsync();
    }

    // Demo data (fake members/group/payments with publicly-known
    // credentials) must never be created in a live Staging/Production
    // database - only Development and the integration tests' "Testing"
    // environment get it. Roles and the SuperAdmin account are still
    // seeded everywhere (see DataSeeder.SeedAsync).
    var seedDemoData = app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Testing");

    await DataSeeder.SeedAsync(app.Services, seedDemoData);
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
else
{
    // HSTS only outside Development: it tells browsers to remember
    // "always use HTTPS for this host", which is exactly wrong for a
    // local http://localhost dev loop.
    app.UseHsts();
}

// Rewrites HttpContext.Connection.RemoteIpAddress (and the request scheme)
// from X-Forwarded-For/X-Forwarded-Proto when the immediate caller is a
// *trusted* proxy - without this, every request behind any reverse proxy
// or load balancer (Nginx, IIS/ARR, a container platform's ingress, ...)
// looks like it came from the proxy's own address. That silently breaks
// two things that assume RemoteIpAddress is the real client:
//  - RateLimiting's per-IP partitioning above (AuthPolicy exists
//    specifically to slow down credential-stuffing on /auth/login; behind
//    an unconfigured proxy every user shares one partition, so either
//    legitimate users lock each other out, or the limit stops meaningfully
//    limiting any single attacker).
//  - UseHttpsRedirection() below, which needs X-Forwarded-Proto to know
//    the original request was already HTTPS when TLS terminates at the
//    proxy - otherwise it can force a redirect loop.
//
// Only enabled when ReverseProxy:TrustedProxies/TrustedNetworks is
// explicitly configured (see SECRETS.md) - trusting these headers from an
// address that isn't a proxy you control lets any client spoof its own IP
// and walk straight through the auth rate limiter, which would be worse
// than today's behavior. No configuration = no change from today: raw
// RemoteIpAddress keeps being used, which is correct for a directly
// exposed deployment or local dev.
var forwardedHeadersOptions = BuildForwardedHeadersOptions(app.Configuration, app.Logger);
if (forwardedHeadersOptions is not null)
{
    app.UseForwardedHeaders(forwardedHeadersOptions);
}

// Defense in depth for a misconfigured client base URL that produces a
// doubled slash (e.g. "/api/v1//auth/refresh-token" when the client's own
// base URL setting ends in "/" and the caller also prefixes its path with
// "/") - ASP.NET Core's routing treats "//" as a literal empty path
// segment and does not match any route, which otherwise 404s a request
// that was clearly meant for a real endpoint. Collapsing repeated slashes
// before routing runs means a client-side base-URL slip like this degrades
// gracefully instead of breaking the whole request (this shipped once as
// exactly this bug in the frontend's own base URL - see api.ts).
app.Use(async (context, next) =>
{
    var path = context.Request.Path.Value;
    if (path is not null && path.Contains("//", StringComparison.Ordinal))
    {
        context.Request.Path = new PathString(CollapseRepeatedSlashes(path));
    }

    await next(context);
});

// Pushes ASP.NET Core's own per-request TraceIdentifier (the same value
// ExceptionHandlingMiddleware already returns to the client as an error
// response's traceId) into Serilog's LogContext *before*
// UseSerilogRequestLogging runs, so both its own automatic
// request-completed summary line and every log line written anywhere else
// during this request carry a CorrelationId a support engineer can grep
// logs for, given only what the client saw in an error response.
app.Use(async (context, next) =>
{
    using (Serilog.Context.LogContext.PushProperty("CorrelationId", context.TraceIdentifier))
    {
        await next(context);
    }
});

app.UseSerilogRequestLogging();

app.UseMiddleware<ExceptionHandlingMiddleware>();

app.UseMiddleware<SecureHeadersMiddleware>();

app.UseHttpsRedirection();

app.UseCors(CorsPolicyName);

// Serves avatar files (see LocalAvatarStorageService) from wherever they are
// actually stored - either the default wwwroot/uploads/avatars, or
// Storage:AvatarsRootPath if configured (recommended on runasp.net; see
// StorageOptions and SECRETS.md) - so the physical location can move to a
// deploy-persistent folder without changing the relative URL
// ("/uploads/avatars/...") already stored on ApplicationUser.ProfilePictureUrl
// rows. Placed after CORS (so cross-origin <img> loads from the frontend dev
// server work) and before auth - avatar files are public static assets, not
// endpoints that need a JWT.
//
// A request for an avatar that no longer exists on disk (e.g. it was
// uploaded before a redeploy wiped a non-persisted storage folder) gets a
// small default placeholder image with a 200, not a bare 404 - a broken
// <img> icon is a worse experience than a generic avatar for something as
// low-stakes as a missing profile picture.
// IAvatarStorageService is registered Scoped (it depends on nothing
// scope-specific itself, but AddScoped is the safe default for services
// registered via DI generally) - resolving it directly from the root
// provider here would throw, so a short-lived scope is created just to
// read the folder path (a plain string, safe to use after the scope is
// disposed) rather than changing its registration to Singleton just for
// this one startup-time read.
string avatarsFolderPath;
using (var avatarStorageScope = app.Services.CreateScope())
{
    var avatarStorage = avatarStorageScope.ServiceProvider
        .GetRequiredService<Gam3eya.Application.Common.Interfaces.IAvatarStorageService>();
    avatarsFolderPath = avatarStorage.GetFolderPath();
}
Directory.CreateDirectory(avatarsFolderPath);

// A plain, licence-free generic-person silhouette - intentionally boring so
// nobody mistakes it for an actual member's photo. Kept inline (rather than
// a file on disk) so it can never itself go missing the same way an
// uploaded avatar can.
const string DefaultAvatarSvg =
    "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 128 128\">" +
    "<rect width=\"128\" height=\"128\" fill=\"#E5E7EB\"/>" +
    "<circle cx=\"64\" cy=\"48\" r=\"24\" fill=\"#9CA3AF\"/>" +
    "<path d=\"M20 116c0-24.3 19.7-44 44-44s44 19.7 44 44\" fill=\"#9CA3AF\"/>" +
    "</svg>";

app.MapGet("/uploads/avatars/{fileName}", (string fileName) =>
{
    // Path.GetFileName strips any directory separators the route model
    // didn't already reject, so a value like "..%2f..%2fappsettings.json"
    // can't escape avatarsFolderPath - this endpoint only ever reads a
    // single file directly inside it, never a subdirectory.
    var safeFileName = Path.GetFileName(fileName);
    var filePath = Path.Combine(avatarsFolderPath, safeFileName);

    if (!System.IO.File.Exists(filePath))
    {
        return Results.Content(DefaultAvatarSvg, "image/svg+xml");
    }

    var contentType = Path.GetExtension(filePath).ToLowerInvariant() switch
    {
        ".png" => "image/png",
        ".gif" => "image/gif",
        ".webp" => "image/webp",
        _ => "image/jpeg",
    };

    return Results.File(filePath, contentType);
}).AllowAnonymous();

app.UseStaticFiles();

app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

// Real-time notifications (WebSocket, falling back to SSE/long-polling).
// Same CORS policy as the REST API; auth comes from the JWT handler, which
// accepts ?access_token= for /hubs paths only.
app.MapHub<NotificationHub>(NotificationHub.Path)
    .RequireCors(CorsPolicyName);

// Liveness: "is the process still running at all" - deliberately runs no
// checks (Predicate = _ => false), so it can't be dragged down by a slow
// dependency. An orchestrator (Docker/Kubernetes) restarting the
// container in response to *this* failing should only ever mean the
// process itself is stuck/deadlocked, never "the database is briefly
// unreachable" - that's what /health/ready is for instead.
app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => false,
    ResponseWriter = HealthCheckResponseWriter.WriteAsync,
});

// Readiness: "can this instance actually serve requests right now" -
// runs every check tagged "ready" (currently just DatabaseHealthCheck).
// A load balancer/orchestrator should stop routing traffic here while
// this fails, without restarting the container over it.
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready"),
    ResponseWriter = HealthCheckResponseWriter.WriteAsync,
});

// Diagnostics only - never used by a load balancer/orchestrator to decide
// anything (see PaymobHealthCheck's doc comment for why Paymob being down
// must never affect /health/ready). Anonymous, like the other two, since
// this is a plain "is the host up" network check with nothing sensitive
// in its response.
app.MapHealthChecks("/health/paymob", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("diagnostics"),
    ResponseWriter = HealthCheckResponseWriter.WriteAsync,
});

app.Run();

// Reads ReverseProxy:TrustedProxies (individual IPs) and/or
// ReverseProxy:TrustedNetworks (CIDR ranges, e.g. "10.0.0.0/8") from
// configuration. Returns null - meaning "don't touch RemoteIpAddress,
// keep current behavior" - unless at least one trusted source is
// configured, so this is opt-in rather than something that could
// accidentally start trusting spoofable headers from the public internet
// on a deployment nobody configured for it.
// Fully-qualified Microsoft.Extensions.Logging.ILogger - Serilog is also
// in scope in this file (see `using Serilog;` for Log.Logger setup at the
// top), and Serilog.ILogger is a different type with the same short name,
// so the bare "ILogger" here would otherwise be ambiguous.
static ForwardedHeadersOptions? BuildForwardedHeadersOptions(
    IConfiguration configuration,
    Microsoft.Extensions.Logging.ILogger logger)
{
    var trustedProxies = configuration.GetSection("ReverseProxy:TrustedProxies").Get<string[]>()
        ?? [];
    var trustedNetworks = configuration.GetSection("ReverseProxy:TrustedNetworks").Get<string[]>()
        ?? [];

    if (trustedProxies.Length == 0 && trustedNetworks.Length == 0)
    {
        logger.LogWarning(
            "ReverseProxy:TrustedProxies/TrustedNetworks is not configured - RemoteIpAddress will be " +
            "the direct TCP peer. If this API sits behind a reverse proxy/load balancer, the per-IP " +
            "auth rate limiter is seeing the proxy's address for every request, not real client IPs. " +
            "See SECRETS.md.");
        return null;
    }

    var options = new ForwardedHeadersOptions
    {
        ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
        // Require the *immediate* hop to be one of our known
        // proxies/networks before trusting the header it sent - this is
        // what stops an arbitrary client from just setting
        // X-Forwarded-For themselves.
        ForwardLimit = 1,
    };

    // Fully-qualified throughout: Microsoft.AspNetCore.HttpOverrides is
    // imported at the top of this file and used to carry its own IPNetwork
    // type, so System.Net.IPAddress/IPNetwork are spelled out to say which
    // one is meant. The HttpOverrides IPNetwork (and KnownNetworks) are
    // obsolete as of ASP.NET Core 9 - KnownIPNetworks + System.Net.IPNetwork
    // replace them (ASPDEPR005).
    foreach (var proxy in trustedProxies)
    {
        if (System.Net.IPAddress.TryParse(proxy, out var address))
        {
            options.KnownProxies.Add(address);
        }
        else
        {
            logger.LogWarning("Ignoring invalid ReverseProxy:TrustedProxies entry '{Proxy}'.", proxy);
        }
    }

    foreach (var network in trustedNetworks)
    {
        // System.Net.IPNetwork.TryParse takes the whole CIDR string and
        // also rejects a prefix with host bits set (e.g. 10.1.2.3/8),
        // which the old manual split + constructor silently accepted.
        if (System.Net.IPNetwork.TryParse(network, out var ipNetwork))
        {
            options.KnownIPNetworks.Add(ipNetwork);
        }
        else
        {
            logger.LogWarning(
                "Ignoring invalid ReverseProxy:TrustedNetworks entry '{Network}' - expected CIDR form e.g. 10.0.0.0/8.",
                network);
        }
    }

    return options;
}

// Collapses any run of 2+ consecutive '/' into a single '/', leaving
// everything else (including a leading '/') untouched. Used only for the
// request path defense-in-depth normalization above.
static string CollapseRepeatedSlashes(string path)
{
    var result = new System.Text.StringBuilder(path.Length);
    var previousWasSlash = false;

    foreach (var ch in path)
    {
        if (ch == '/')
        {
            if (previousWasSlash)
            {
                continue;
            }

            previousWasSlash = true;
        }
        else
        {
            previousWasSlash = false;
        }

        result.Append(ch);
    }

    return result.ToString();
}

// Exposes the top-level-statement-generated Program class to
// Gam3eya.IntegrationTests, which needs to reference it as the generic
// argument for WebApplicationFactory<Program>.
public partial class Program { }

