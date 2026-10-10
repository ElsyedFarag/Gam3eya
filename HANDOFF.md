# تسليم: ما اتغيّر وكيف تنشره بأمان

> **تحذير أمانة:** كل كود C# هنا اتكتب **بدون** إمكانية `dotnet build` أو تشغيل أي اختبار. اتفحصت صياغته (0 أخطاء في 499 ملف) واتراجعت أسماء الخصائص والتوقيعات المعتمد عليها، لكن **لسه ما اتبناش**. الواجهة (`tsc` + `oxlint` + `vite build`) نجحت فعليًا. افترض إن أول `dotnet build` ممكن يطلع أخطاء تجميع صغيرة.

## 0. قبل أي شيء (أمان)
1. **غيّر كلمة سر قاعدة البيانات الآن** (كانت مكتوبة في `appsettings.json`/`AUDIT.md`). اتشالت من الملفات هنا، لكن أي نسخة قديمة اتشاركت مسرّبة. نضّف تاريخ Git (`git filter-repo`).
2. استخدم `ConnectionStrings__DefaultConnection` كمتغير بيئة في كل بيئة حقيقية.

## 1. خطوات التحقق (بالترتيب)
```bash
dotnet restore Gam3eya.sln
dotnet build  Gam3eya.sln -c Release          # 1) أصلح أي خطأ تجميع (ابعتهولي)
dotnet test   tests/Gam3eya.IntegrationTests   # 2) الاختبارات الجديدة والقديمة
dotnet ef migrations add Phase1And2 -p src/Gam3eya.Infrastructure -s src/Gam3eya.API   # 3) migration واحدة
cd frontend && npm ci && npx tsc -p tsconfig.app.json --noEmit && npm run build        # 4)
```
- `Sentry.Serilog 5.14.0` في `Directory.Packages.props` غير متحقق منه — ارفعه لآخر 5.x لو الـ restore رفضه.
- لو اختبار فشل: غالبًا بيكشف سلوك حقيقي أو افتراض غلط في بيانات الديمو — ابعتلي المخرجات.
- **الـ migration تضيف:** أعمدة `RefreshTokens` (UserAgent, DeviceLabel, SessionStartedAt)، `Users.AuthenticatorEnabled`، جدول `FeatureFlags`. كلها nullable/افتراضية — آمنة على بيانات موجودة. راجع ملف الـ migration قبل التطبيق.

## 2. اللي اتضاف (حسب الأولوية في طلبك)
| البند | الحالة | ملاحظات |
|---|---|---|
| إدارة الجلسات (عرض/إلغاء الأجهزة) | ✅ كود + اختبار | `/settings/security` |
| TOTP (Authenticator) + recovery codes | ✅ | قفل الحساب عند التخمين؛ مفيش منع إعادة استخدام نفس الكود داخل نافذة 90 ث (سلوك Identity) |
| CSP كـ HTTP header | ✅ Report-Only | حوّلها لـ enforce بعد أسبوع هادي (`CSP_HEADER_NAME`) |
| واجهة سجل التدقيق + تصدير CSV | ✅ | وكمان: قرارات الأدمن (سحب/شحن/KYC/تعطيل/اشتراكات/خطط/flags/استيراد) بقت **بتتسجّل** (كانت لا) |
| تنبيه دخول من جهاز جديد | ✅ داخل التطبيق | إيميل/SMS مؤجل |
| Sentry (باك + فرونت) | ✅ اختياري | متوقف بدون DSN؛ البيانات الحساسة بتتشال |
| Staging معزول + CI | ✅ ملفات | محتاج تجهيز بيئة فعلية |
| Feature flags | ✅ | SuperAdmin بس، `FEATURE_FLAGS.md` |
| اختبارات الفلوس | ✅ جزئي | محفظة/سحب/دفع قسط/webhook بايموب. **ناقص:** payout، اشتراكات، reversal، سباق متزامن (يحتاج SQL Server) |
| إصلاح دقة المبالغ | ✅ | كان `> 0` بس؛ دلوقتي خانتين عشريتين + منع overflow |
| SignalR للإشعارات | ✅ | instance واحد؛ Redis backplane للتوسع (`REALTIME.md`) |
| Runbook + DR + أدوات backup/restore | ✅ ملفات | **لازم تجرّب `ops/restore-drill.sh` على نسخة حقيقية** |
| Status Page | ✅ | + مراقب خارجي على `/health/live` |
| إيقاف طارئ للسحب/الشحن/الدفع من المحفظة | ✅ كود + اختبار | قسم في `/admin/feature-flags`؛ `FEATURE_FLAGS.md` |
| تقارير الأدمن | ✅ | `/admin/analytics` |
| استيراد Excel | ✅ | `/admin/import` — إشعار داخل التطبيق فقط |

## 3. ما بعد المرحلة الأولى (تحديث)

### ✅ اتنفّذ في الجولة دي (كود مكتوب بدون `dotnet build` - نفس تحذير أعلى الصفحة)
| البند | الملفات | الإجراء المطلوب منك |
|---|---|---|
| **إيميل الدعوة للاستيراد الجماعي** عبر طابور (outbox + BackgroundService، بدون مكتبات جديدة) | `InvitationEmailOutbox` (Domain + Configuration + DbSet)، `SendPendingInvitationEmailsCommand`، `InvitationEmailDispatcherBackgroundService`، تعديل `CommitGroupImportCommandHandler`، إعداد `BackgroundJobs:InvitationEmailDispatcher` | **migration جديدة:** `dotnet ef migrations add InvitationEmailOutbox -p src/Gam3eya.Infrastructure -s src/Gam3eya.API` |
| إصلاح أمني صغير: ترميز HTML لاسم الجمعية/الاسم الأول داخل إيميل الدعوة (كانت بتتحط في الـ HTML خام) | `EmailService.SendGroupInvitationAsync` | - |
| **اختبار تزامن حقيقي على SQL Server** (Testcontainers) | مشروع جديد `tests/Gam3eya.SqlServerTests` (سحب متزامن للرصيد كله، وموافقة+رفض لنفس طلب السحب) | `dotnet test tests/Gam3eya.SqlServerTests` (محتاج Docker؛ بيتخطّى لو مفيش. لو فشل غالبًا بيكشف خطأ حقيقي في الفلوس) |
| **نشر Staging تلقائي** | `.github/workflows/deploy-staging.yml` (SSH + docker compose، بيشتغل بعد نجاح CI على فرع `staging`) | ضبط 4 secrets (في أول الملف). مبيعملش حاجة لحد ما تضبط `STAGING_SSH_HOST` |
| **CI** (الملف كان مذكور في `FINAL_REPORT.md` لكنه **مش موجود في الأرشيف**) | `.github/workflows/ci.yml` (بناء + 3 مجموعات اختبار + فحص ثغرات + الواجهة) | أول تشغيل هو أول تحقق فعلي |
| **تتبع الاستخدام (Mixpanel) بموافقة المستخدم** - مجهول الهوية، بدون حزمة npm | `src/lib/analytics.ts`، `hooks/useAnalyticsConsent.ts`، `hooks/usePageViewTracking.ts`، `AnalyticsConsentBanner`، `AnalyticsPreference` (داخل صفحة الشروط)، تعديل `App.tsx` وCSP (nginx + `index.html`) وDockerfile وcompose | ضبط `VITE_MIXPANEL_TOKEN` و`VITE_MIXPANEL_API_HOST` و`ANALYTICS_ORIGIN`. بدون التوكن الميزة كلها مقفولة. **راجع نص الخصوصية قانونيًا** قبل التفعيل |
| **تنبيهات Sentry كـ كود** | `ops/sentry/alert-rules.json` + `apply-alerts.sh` (issue جديد / regression / ارتفاع مفاجئ) | جرّب `DRY_RUN=1` الأول. محتاج `SENTRY_AUTH_TOKEN` بصلاحية alerts:write |

### ⏸️ لسه ما اتنفّذش
- **خارج النطاق بقرارك:** الإحالات والمكافآت، والعملات المتعددة (المحفظة تفضل محفظة واحدة لكل مستخدم).
- **KYC الآلي:** خارج النطاق بقرارك (يحتاج مزوّد خارجي وعقد).

- **لا يوجد بنود متبقية** من القائمة الأصلية.

## 3.5 فريق الإدارة وتوزيع الأدوار (مسئول النظام)

**الفكرة:** `SuperAdmin` = "مسئول النظام" (الحساب اللي بيتعمل من `SuperAdmin:Email/Password` في الإعدادات). هو الوحيد اللي بيضيف حسابات إدارية ويوزّع الأدوار. الحساب الجديد بيوصله إيميل برابط يختار منه كلمة المرور بنفسه - مسئول النظام مش بيعرف كلمة مرور حد.

| الدور | بيعمل إيه |
|---|---|
| `SuperAdmin` مسئول النظام | كل حاجة + إدارة الفريق + الباقات والاشتراكات والميزات |
| `Admin` مشرف عام | كل شاشات الإدارة اليومية (زي الأول بالظبط) بدون إدارة الفريق |
| `Finance` مسئول مالي | سحب المحافظ + شحن إنستاباي + تقرير التطابق + اللوحة |
| `Support` الدعم الفني | تذاكر الدعم + عرض المستخدمين والجمعيات |
| `Compliance` مسئول الهوية | مراجعة KYC + عرض المستخدمين |
| `Auditor` مراجع | قراءة فقط: اللوحة والتقارير وسجل المراجعة والمستخدمين والجمعيات |

**مكان القواعد (ملف واحد):** `src/Gam3eya.Contracts/Constants/StaffAccess.cs`. تغيير صلاحية دور = تعديل هناك فقط، والـ controllers والـ handlers والواجهة بتتبعه.

**اللي اتغيّر:**
- Backend: أدوار جديدة في `Roles.cs` وبتتزرع تلقائيًا عند الإقلاع (بدون migration)، وسياسة صلاحية لكل permission في `Program.cs`، و`[Authorize(Policy=...)]` على كل action في controllers الإدارة، و26 handler بقوا بيفحصوا `HasPermission` بدل "SuperAdmin أو Admin". الـ bypass اللي بيسمح للأدمن بالوصول لأي جمعية/دفعة (`IsGlobalAdmin`) ما اتلمسش: الأدوار الجديدة **ما بتشوفش** فلوس الجمعيات من خلاله.
- Endpoints جديدة (SuperAdmin فقط): `GET/POST /admin/staff`، `PUT /admin/staff/{id}/roles`، `POST /admin/staff/{id}/resend-invitation`، `GET /admin/staff/roles`. وللجميع من الموظفين: `GET /admin/access` (الواجهة بتستخدمه عشان تخفي الشاشات).
- قواعد أمان: مينفعش تعدّل أدوارك بنفسك (فمستحيل تفضل من غير مسئول نظام)، وتعطيل/تفعيل أي حساب إداري لمسئول النظام فقط، وكل إنشاء/تغيير بيتسجل في سجل المراجعة (`StaffCreated`, `StaffRolesChanged`, `StaffInvitationResent`).
- Frontend: صفحة `/admin/staff` ("فريق الإدارة")، والـ sidebar والـ routes بتظهر/تتفتح حسب الصلاحية (`RequirePermission`)، وصفحة تذكرة الدعم بتعرض واجهة الموظف لأي حد معاه `support.handle`.
- اختبارات: `StaffAccessTableTests` (جدول الصلاحيات)، `BackOfficeAuthorizationCoverageTests` (بيفشل لو action جديد في controller إدارة نسي صلاحيته)، `StaffManagementTests` (من الإنشاء للدخول للرفض)، و`FakeEmailService` بدل SMTP الحقيقي في كل اختبارات التكامل.

**لازم تعرف:**
- سحب دور أو تغييره بيقفل الـ refresh tokens، لكن الـ access token اللي اتصدر بيفضل بالأدوار القديمة لحد ما ينتهي (`JwtSettings:ExpiryMinutes`: **60 افتراضيًا في `appsettings.json`، و15 في مثال الإنتاج**). لو عايز قطع فوري قلّل المدة.
- أول مسئول نظام لازم يتعمل بالإعدادات (`SuperAdmin:Password`)، مفيش واجهة تسجيل لأول حساب.
- الأدوار (مين بيعمل إيه) اقتراح مني: راجعها وعدّل الجدول لو محتاج توزيع مختلف.
- لسه: صفحات إدارة قليلة بتعرض زراير (زي تعطيل مستخدم) من غير إخفاء حسب الصلاحية؛ المراجع (Auditor) هيشوف الزرار بس السيرفر هيرفضه. وما فيش إلزام بالتحقق بخطوتين (2FA) للموظفين.

## 3.6 مراقبة الخدمات الخلفية وتنبيهات Sentry

**المشكلة اللي اتحلت:** كان بيوصل Sentry بس فشل دورة كاملة (استثناء). لكن رسالة بتفشل نهائيًا بعد المحاولات، أو طابور واقف، أو خدمة وقفت من غير خطأ، كل ده كان بيحصل بصمت.

- **نبض لكل خدمة (Heartbeat):** الخدمات الثمانية بتسجّل "خلّصت دورة بنجاح"، والحارس بيكتشف أي خدمة وقفت (`Stalled`).
- **الحارس `BackgroundHealthWatchdogBackgroundService`** (كل 5 دقائق، قراءة فقط) بيفحص: طوابير الإيميل/واتساب-SMS/الإشعارات (عالقة أو فشلت نهائيًا)، طلبات السحب وشحن إنستاباي المنتظرة مراجعة أكتر من 24 ساعة، الدفعات بحالة Failed، والخدمات الواقفة. كل مشكلة = سطر `LogError` يبدأ بـ `[BackgroundJob:<Job>][<Code>]`، ونفس المشكلة ما بتتكررش قبل 6 ساعات (وبتنبّه فورًا لو اتحلّت ورجعت).
- **Sentry:** `BackgroundJobSentryEnricher` بيضيف tags وfingerprint لكل مشكلة عشان كل واحدة تبقى issue مستقلة، وقاعدة جديدة `Gam3eya: background job alert` في `ops/sentry/alert-rules.json`. الخطوات كاملة بالعربي في `ops/sentry/README.md`.
- **API:** `GET /admin/monitoring/background` (الحالة الحالية: SuperAdmin وAdmin وAuditor) و`POST /admin/monitoring/test-alert` (تنبيه تجريبي، SuperAdmin فقط).
- **ملاحظة مهمة:** صرف الدفعات وطلبات السحب هنا **يدويين** (موظف بيراجع)، مفيش خدمة صرف أوتوماتيك. فالتنبيه معناه "فلوس منتظرة موظف". والدفعات حالة `Failed` موجودة في الـ enum لكن مفيش كود بيضبطها حاليًا، فالفحص جاهز لو اتضافت.
- **اتفحص:** الأقواس والمراجع ومنطق الـ parser والـ cooldown والـ enricher بالاختبارات المكتوبة (لسه ما اتشغلتش). **ما اتفحصش:** إن Sentry.Serilog فعلاً بيملى `Message.Formatted` بالشكل المتوقع: ده أول حاجة يتأكد منها التنبيه التجريبي. القاعدة نفسها شغالة على نص الرسالة فمش معتمدة على الـ tags.
- اختبارات: `BackgroundMonitoringUnitTests`، `BackgroundHealthTests`.

## 4. مخاطر لازم تنتبه لها عند النشر
1. **النشر الأول على الإنتاج:** فعّل الـ CSP في وضع Report-Only فقط، وراقب `POST /api/v1/csp-report` قبل الإجبار.
2. **SignalR خلف proxy:** لازم يسمح بـ WebSocket (`Upgrade`/`Connection`)، ومتخليش access log يسجل query string لمسار `/hubs`.
3. **أكتر من instance:** SignalR + cache الـ feature flags محتاجين تفكير (backplane / تأخير 30 ث).
4. **الاختبارات المالية** بتفترض بيانات الديمو (5 مستخدمين، جمعية واحدة، باقة مجانية 1 جمعية/8 أعضاء). لو غيّرت الـ seed ممكن تفشل.
5. **كل ملفات ops/** مكتوبة للـ Docker؛ لو على runasp.net نسخ لوحة التحكم تغطي الـ DB بس.
6. **الـ migrations بتتطبّق تلقائيًا في Production:** `Program.cs` بينادي `Database.MigrateAsync()` عند الإقلاع في أي بيئة غير `Testing`، عكس اللي مكتوب في `DEPLOYMENT.md` ("فقط Development/Testing"). يعني أي migration جديدة هتتطبّق أول ما النسخة الجديدة تشتغل، من غير مراجعة سكريبت. قرّر: تلتزم بالمكتوب في `DEPLOYMENT.md` (احصر `MigrateAsync` في Development) ولا تعدّل الوثيقة.
7. **الـ CSP في `index.html` (الـ meta) كان بيمنع Sentry:** الـ meta دايمًا مُنفَّذ (مش Report-Only) وكان `connect-src` فيه الـ API بس، يعني تقارير Sentry من المتصفح كانت بتتحجب في الإنتاج بصرف النظر عن إعدادات nginx. أضفت نطاقات Sentry ingest وMixpanel للـ meta. تأكد من إقليم مشروعك (us/de) وشيل النطاقات اللي مش بتستخدمها.
8. **لازم تولّد migration `InvitationEmailOutbox` قبل أول تشغيل أو نشر:** EF Core 9+ بيرمي استثناء من `MigrateAsync()` لو الـ model مختلف عن الـ snapshot، فالـ API ممكن ما يقومش خالص (وده يشمل نشر staging التلقائي). أضفت `MigrationsInSyncTests` عشان الـ CI يفشل بدل ما النشر يفشل.
