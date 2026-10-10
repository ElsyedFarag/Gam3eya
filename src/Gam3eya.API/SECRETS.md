This project reads its real secrets from .NET User Secrets in Development
(or from environment variables / a secret store in other environments) -
never from appsettings.json, which is committed to git.

Run these from src/Gam3eya.API (the UserSecretsId is already set in the
.csproj):

    dotnet user-secrets set "JwtSettings:SecretKey" "<a long random string>"
    dotnet user-secrets set "EmailSettings:SmtpUsername" "<your smtp username>"
    dotnet user-secrets set "EmailSettings:SmtpPassword" "<your smtp app password>"
    dotnet user-secrets set "EmailSettings:FromEmail" "<from address>"
    dotnet user-secrets set "SuperAdmin:Password" "<a strong password, dev only>"
    dotnet user-secrets set "Paymob:SecretKey" "<Paymob Dashboard > Developers > Payment Integrations, starts with sk_>"
    dotnet user-secrets set "Paymob:PublicKey" "<same page, starts with pk_ - safe to expose client-side but still kept out of appsettings.json for consistency>"
    dotnet user-secrets set "Paymob:HmacSecret" "<Dashboard > Developers > Payment Integrations > HMAC>"
    dotnet user-secrets set "Twilio:AccountSid" "<Twilio Console > Account > Account SID>"
    dotnet user-secrets set "Twilio:AuthToken" "<Twilio Console > Account > Auth Token>"
    dotnet user-secrets set "Vapid:PublicKey" "<output of: npx web-push generate-vapid-keys>"
    dotnet user-secrets set "Vapid:PrivateKey" "<same command's output>"

In non-Development environments, set the same keys as environment
variables instead (ASP.NET Core config binds "JwtSettings:SecretKey" to
the env var JwtSettings__SecretKey), or pull them from your secret store
(Azure Key Vault, AWS Secrets Manager, etc.).

IMPORTANT: The Gmail app password that was previously hardcoded in
appsettings.json has been removed from this repo, twice now - it came
back a second time after the first cleanup (see git history / FIXES.md),
so appsettings.json has been reviewed line by line as of this change to
confirm no secret values remain in it (everything sensitive is now
literally the string "REPLACE_WITH_USER_SECRETS_OR_ENV_VAR"). If any of
the following were ever committed with a real value, treat them as
compromised and rotate them regardless of whether they were "just test/dev"
credentials: the Gmail app password, the JWT SecretKey (rotating it signs
every existing access/refresh token out - expected, not a bug), the
production database password, and the Paymob SecretKey/PublicKey/HmacSecret.

Paymob (Payments): "Paymob:IntegrationId" (the numeric id of your Online
Card/wallet integration), "Paymob:NotificationUrl" and
"Paymob:RedirectionUrl" are not secrets and can stay in appsettings.json
per environment - only SecretKey/PublicKey/HmacSecret must come from user
secrets or environment variables. NotificationUrl must be a publicly
reachable HTTPS URL (Paymob's servers call it directly) - use a tunnel
(e.g. ngrok) while developing locally, since Paymob cannot reach
localhost. RedirectionUrl must point at the *frontend*, not this API -
set it to "{your frontend origin}/payments/gateway/result" (see
frontend/src/pages/payments/GatewayPaymentResultPage.tsx), the page that
reads the browser back after checkout and asks this API for the trusted
transaction status rather than trusting anything in Paymob's own redirect
query string. Test against Paymob's sandbox credentials before switching
to production keys.

Paymob (extra wallet top-up methods): the wallet's "شحن الرصيد" can offer
mobile wallets - Vodafone Cash / Orange Cash / e& (one Paymob "Mobile Wallets" integration ->
"Paymob:WalletIntegrationId"), Fawry (Paymob "Kiosk" integration ->
"Paymob:KioskIntegrationId") and InstaPay ("Paymob:InstapayIntegrationId",
which Paymob still lists as "coming soon" in Egypt). Each is its own
integration you create/enable in the Paymob dashboard; leave the id at 0
and that method is simply not shown. IMPORTANT: Paymob only honours the
notification_url we send for *card* integrations, so on EACH of these
integrations set "Transaction processed callback" (Developers > Payment
Integrations > the integration) to the same webhook URL as
"Paymob:NotificationUrl" - otherwise a paid top-up is never credited.

Paymob API Key (in-app wallet + Fawry screens): "Paymob:ApiKey" (Dashboard >
Settings > Account Info) is a real credential - User Secrets / environment
variable only. With it set AND "Paymob:WalletIntegrationId" /
"Paymob:KioskIntegrationId" configured, the wallet top-up uses in-app screens
(enter the wallet number -> SMS payment link; generate a Fawry reference code)
instead of sending the member to Paymob's hosted page. Without it those two
methods keep using the hosted page. Either way each integration needs its
"Transaction processed callback" set to the webhook URL in Paymob's dashboard.

InstaPay (manual wallet top-up): while Paymob's InstaPay integration isn't
enabled, "InstaPay:ReceiverName" / "InstaPay:ReceiverAddress" (the IPA or
phone the members transfer to) / optional "InstaPay:PayUrl" (an https link
that opens the InstaPay app) turn on a manual flow: the member transfers,
types the transfer's reference number, and an admin verifies it in
"الإدارة > شحن المحفظة (إنستاباي)" before the wallet is credited. None of
these are secrets. Leave ReceiverAddress empty to hide the method.

⚠️ API versioning note: every route in this API now lives under
"/api/v1/..." (see ApiVersionRouteConvention). NotificationUrl points at
this API's own webhook endpoint, so it must end in
".../api/v1/payments/gateway/paymob/webhook" - appsettings.json has
already been updated, but if you'd copied the old URL into Paymob's
dashboard directly (Developers > Payment Integrations > this
integration > Notification URL), update it there too, or Paymob's
webhook calls will 404 against the old unversioned path.

Paymob integration ids - which id is which (Dashboard > Developers > Payment Integrations, "Integration ID" column):

    Paymob:IntegrationId          "Online Card"     card top-up + subscriptions   (Test example: 5769181)
    Paymob:WalletIntegrationId    "Mobile Wallet"   Vodafone Cash / Orange / e& / WE - ONE integration, the
                                                    network comes from the wallet's phone number (Test example: 5814467)
    Paymob:KioskIntegrationId     "Kiosk"           Fawry reference code
    Paymob:InstapayIntegrationId  0 until Paymob enables InstaPay for the account

A "Cash Collection" integration (a courier collects cash) is a different product and is NOT used by this app;
never copy its id into any of the keys above. Paymob:PublicKey must be the egy_pk_test_.../egy_pk_live_... key,
not the long base64 "API Key" (that one is Paymob:ApiKey). The integration ids, SecretKey and PublicKey must all
come from the SAME Paymob account and the SAME Test/Live mode.

If a payment start fails with "Integration ID/Name does not exist" (HTTP 404): at startup and on every failed call
the API logs (secret-free) the effective ids, the key mode and a fingerprint of the SecretKey - compare the
fingerprint with `echo -n <key copied from the dashboard> | sha256sum | cut -c1-8`. A different fingerprint means an
older value is being supplied by user-secrets or an environment variable (check `dotnet user-secrets list`).

Paymob (Payouts / Vodafone Cash disbursement): this is a SEPARATE Paymob
product from the one above - a different portal
(https://payouts.paymobsolutions.com, or the staging host
https://stagingpayouts.paymobsolutions.com for testing) with its own
onboarding/commercial approval and its own OAuth2 credentials
(PayoutsClientId/PayoutsClientSecret/PayoutsUsername/PayoutsPassword -
all four are secrets, get them from your Payouts Portal dashboard, not
the regular Paymob Dashboard). "Paymob:PayoutsBaseUrl" is not a secret
and can stay in appsettings.json. Without these four values set, a
beneficiary's "اطلب مستحقك" request fails with a clear Arabic error
telling them the payout gateway isn't configured - the rest of the app
still works normally; Owner/Manager can still record a payout manually
via POST /api/payouts/{id}/pay in the meantime. While testing against
staging, use one of Paymob's published test wallet numbers (e.g.
01023456789 for vodafone) - these only return a success response on the
staging host, never in production.

Twilio (WhatsApp/SMS): "Twilio:WhatsAppFromNumber" and "Twilio:SmsFromNumber"
are not secrets and can stay in appsettings.json - only AccountSid/AuthToken
must come from user secrets or environment variables. While developing,
use Twilio's WhatsApp Sandbox number (whatsapp:+14155238886) as
WhatsAppFromNumber - recipients must first join the sandbox by sending it
the given join code from WhatsApp before they can receive messages from
it. Registration collects a phone number for every user, but
WhatsApp/SMS notifications only ever go out once that number is verified
via POST /api/auth/phone/request-otp then /api/auth/phone/verify-otp (a
6-digit SMS code, ~3 minutes validity) - see ExternalMessageDispatcher,
which checks PhoneNumberConfirmed. The frontend needs a screen for this;
it's not currently wired into the registration flow automatically.

VAPID (browser push notifications): generate a key pair with

    npx web-push generate-vapid-keys

(needs Node.js - this is a one-time setup step, not a runtime
dependency of the API). Put PublicKey and PrivateKey into
"Vapid:PublicKey"/"Vapid:PrivateKey" via user secrets or environment
variables the same way as Twilio's AccountSid/AuthToken above - both
are secrets (PrivateKey especially: anyone who has it can send push
notifications impersonating this server to every subscribed browser).
"Vapid:Subject" is not a secret and can stay in appsettings.json - it's
a mailto: or https: URL identifying this server's operator, which
browsers' push services use to contact you if this integration sends
too much/abusive traffic; update it to a real address you monitor.
Until these are set, PushNotificationDispatcherBackgroundService's
sweep marks every queued notification as failed after a few retries
(logged, never a hard startup failure) - in-app notifications and
WhatsApp/SMS reminders are unaffected either way, this only touches the
extra "notify even while the tab is closed" channel.

Reverse proxy / load balancer deployments: if this API is not exposed to
the internet directly (i.e. there's an Nginx, IIS/ARR, or a platform
ingress/load balancer in front of it - true for most production setups),
set one or both of:

    "ReverseProxy": {
      "TrustedProxies": [ "10.0.0.5" ],
      "TrustedNetworks": [ "10.0.0.0/24" ]
    }

in appsettings.{Environment}.json (not a secret - these are just your own
infrastructure's addresses, safe to commit) to the address(es)/CIDR
range(s) of the proxy immediately in front of the API. This is what makes
Program.cs enable ASP.NET Core's ForwardedHeadersMiddleware, which
recovers the real client IP from X-Forwarded-For instead of seeing the
proxy's own address for every request. Left unconfigured, the app still
runs correctly, but the per-IP auth rate limiter (RateLimiting.AuthPolicy)
effectively rate-limits "the proxy" as a whole rather than each real
client - deployed like that behind a proxy, either legitimate users can
lock each other out of login, or a real attacker isn't meaningfully
slowed down. Never point this at a range you don't control: trusting
X-Forwarded-For from an untrusted source lets any client claim to be any
IP and walk straight through that same rate limiter.

Persistent storage on runasp.net (avatars + Data Protection keys): a
redeploy on this host commonly replaces the entire application folder,
which wipes anything stored under it - both uploaded avatar files
(wwwroot/uploads/avatars) and ASP.NET Core's Data Protection key ring
(which the framework otherwise stores under a per-user profile folder,
also not guaranteed to survive a redeploy). Not secrets, but the paths
matter for the app to keep working across deploys:

    "Storage": {
      "AvatarsRootPath": "D:\\gam3eya-persistent\\avatars",
      "DataProtectionKeysPath": "D:\\gam3eya-persistent\\dataprotection-keys"
    }

Point both at a folder OUTSIDE the folder runasp.net deploys your build
into (check your hosting control panel for a persistent storage path/FTP
root you control independently of the deploy folder). Left empty,
AvatarsRootPath falls back to wwwroot/uploads/avatars (fine for local
dev) and DataProtectionKeysPath falls back to the framework default (fine
for local dev, NOT fine in Production - the app logs a startup warning if
this is left unset outside Development/Testing). Without
DataProtectionKeysPath set correctly, every password-reset link and email
confirmation link issued before the next deploy silently stops working
the moment that deploy lands.

Paymob sandbox/test credentials (safe to use freely, never process real
money): the mobile-wallet flow's own sandbox only ever succeeds against
the wallet number 01010101010, and any MPIN/OTP prompt from Paymob's test
flow accepts 123456. Any other number correctly returns "Receiver is not
registered" (now translated to Arabic - see PaymobDirectPaymentService) -
that response means the sandbox is working as intended, not that
something is broken. For Payouts staging specifically, see the "Paymob
(Payouts / Vodafone Cash disbursement)" section above for its own test
wallet number.
