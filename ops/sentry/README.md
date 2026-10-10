# تنبيهات Sentry

## ما الذي يُنبَّه عليه
| القاعدة | تُطلَق عندما |
|---|---|
| `Gam3eya: new issue` | ظهور خطأ جديد غير معروف (ما عدا تنبيهات الخدمات الخلفية) |
| `Gam3eya: issue regressed` | خطأ اتحلّ وظهر تاني |
| `Gam3eya: error spike` | 20 حدث أو أكثر في ساعة |
| `Gam3eya: background job alert` | أي سطر سجل يبدأ بـ `[BackgroundJob:` (انظر تحت) |

### تنبيهات الخدمات الخلفية (`[BackgroundJob:<Job>][<Code>]`)
بتصدر من مصدرين:
1. **فشل دورة (sweep):** أي خدمة من الثمانية لو رمت استثناء، بدون Code.
2. **الحارس `Watchdog`** (كل 5 دقائق، يقرأ فقط):

| Job | Code | معناه |
|---|---|---|
| `ExternalMessages` / `InvitationEmails` / `PushNotifications` | `Backlog` | رسائل عالقة Pending أكتر من 15 دقيقة (المرسِل واقف أو المزوّد واقع) |
| نفس الثلاثة | `RecentFailures` | رسائل استنفدت كل المحاولات وفشلت آخر ساعة (ناس مش بيوصلها إيميل/واتساب/إشعار) |
| `WalletWithdrawals` | `ReviewOverdue` | طلبات سحب منتظرة مراجعة موظف أكتر من 24 ساعة |
| `WalletTopUps` | `ReviewOverdue` | شحن إنستاباي منتظر مراجعة أكتر من 24 ساعة |
| `Payouts` | `Failed` | دفعة (Payout) حالتها Failed |
| أي خدمة | `Stalled` | الخدمة ما خلّصتش دورة ناجحة من 3 أضعاف فترتها (واقفة بدون خطأ) |

> **ملاحظة مهمة:** صرف الدفعات وطلبات السحب في النظام ده **بيتراجعوا يدويًا** من الموظفين، مفيش خدمة بتصرف فلوس أوتوماتيك. فالتنبيه هنا معناه "فلوس منتظرة موظف"، مش "خدمة صرف فشلت".

العتبات كلها قابلة للتعديل من `appsettings` تحت `BackgroundJobs:Watchdog` (`OutboxBacklogMinutes`, `FailedLookbackMinutes`, `WithdrawalReviewHours`, `TopUpReviewHours`, `StalledJobFactor`, `AlertCooldown`, `Interval`).
نفس المشكلة ما بتنبّهش أكتر من مرة كل `AlertCooldown` (6 ساعات افتراضيًا)، ولو اتحلّت ورجعت بتنبّه فورًا.

## التركيب (مرة واحدة، حوالي 10 دقائق)
1. **على Sentry:** Settings → Developer Settings → *New Internal Integration* → الاسم `gam3eya-alerts`، الصلاحيات: **Alerts: Read & Write** و**Project: Read** → Save، وانسخ الـ token.
2. **على جهازك** (محتاج `curl` و`jq`):
   ```bash
   export SENTRY_AUTH_TOKEN=...            # من الخطوة 1
   export SENTRY_ORG=اسم-المنظمة            # من رابط Sentry
   export SENTRY_PROJECTS="gam3eya-api"    # اسم/أسماء المشاريع (slug)
   export SENTRY_ENVIRONMENT=production    # اختياري
   # لو حسابك في أوروبا: export SENTRY_URL=https://de.sentry.io
   DRY_RUN=1 ./ops/sentry/apply-alerts.sh  # يعرض فقط ما سيفعله
   ./ops/sentry/apply-alerts.sh            # ينفّذ
   ```
3. **على السيرفر:** اضبط `Sentry__Dsn` (و`Sentry__Environment`). بدون DSN مفيش أي حدث بيتبعت.
4. **اختبار من الأول للآخر:** سجّل دخول كمسئول نظام وادعي
   `POST /api/v1/admin/monitoring/test-alert`
   لازم يظهر issue اسمه `[BackgroundJob:Test][TestAlert]` في Sentry ويوصلك إيميل خلال دقيقة أو اتنين. لو وصل، السلسلة كلها شغالة.
5. **لتشوف الحالة الحالية في أي وقت:** `GET /api/v1/admin/monitoring/background`.

## لو التنبيه التجريبي ما وصلش
- الـ issue ظهر في Sentry بس مفيش إيميل → راجع أن القاعدة اتعملت لنفس المشروع، وأن حسابك عضو فيه (الإيميل بيروح لـ "Active Members").
- الـ issue ما ظهرش → `Sentry__Dsn` غير مضبوط/غلط، أو الـ API محتاج إعادة تشغيل بعد ضبطه.
- الـ issue ظهر لكن من غير tag `alert.kind` → راجع `BackgroundJobSentryEnricher` (بيعتمد على شكل رسالة Serilog→Sentry)، والقاعدة نفسها بتشتغل على نص الرسالة فمش معتمدة عليه.
