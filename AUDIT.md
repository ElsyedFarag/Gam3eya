# AUDIT.md — Gam3eya Production-Hardening Audit (Phase 1, قراءة فقط)

تاريخ الفحص: 2026-09-22
النطاق: `src/*` (API / Application / Infrastructure / Contracts / Domain), `frontend/*`, `tests/*`, ملفات الإعداد والنشر.
لم يتم تعديل أي ملف في هذه المرحلة.

## ⚠️ قيد بيئي مهم — لازم تعرفه قبل أي حاجة تانية

بيئة التنفيذ اللي بشتغل فيها **معزولة عن الإنترنت إلا نطاقات محددة** (pypi/npm/nuget مش من ضمنها فعليًا لـ NuGet -
`api.nuget.org` بيرجع `403 host_not_allowed`)، **ومفيش .NET SDK متاح للتثبيت** (حاولت تثبيت `dotnet-sdk-10.0` عبر
`apt` ورجع 404 لعدم توفر الحزمة فعليًا على مرايا Ubuntu). **معنى ده عمليًا:**

- **مقدرش أنفّذ `dotnet build` ولا `dotnet test` ولا `dotnet list package --vulnerable` في هذه الجلسة.**
- كل الفحص اللي هنا اتعمل **بقراءة الكود يدويًا** (تتبع منطقي دقيق للـ handlers، الـ DI، الـ migrations، الـ
  configurations) مش بتشغيل فعلي، ومفيش تأكيد آلي إن المشروع بيبني حاليًا (baseline) قبل أي تعديل.
- هوجّه أي تعديل قادم بحيث يكون **صحيح لغويًا بأقصى دقة ممكنة بالقراءة**، لكن التأكيد النهائي (`dotnet build` /
  `dotnet test` يعدّوا بدون أخطاء) **لازم يتم عندك محليًا أو في CI** قبل الدمج - هحط له GitHub Actions workflow في
  مرحلة لاحقة عشان يتحقق تلقائيًا، لكن أنا شخصيًا مش قادر أشغّله هنا للتحقق الفوري.
- تحت "محتاج مدخلات مني" في الآخر هوضّح إيه المطلوب منك بالظبط لسد الفجوة دي (تشغيل build/test محلي بعد كل مرحلة
  وإرسال النتيجة، أو إتاحة وصول شبكة لـ NuGet في الجلسة).

هذا قيد على أداتي أنا، مش على جودة الكود نفسه - الفحص اللي جاي بعد كده مبني على قراءة دقيقة للكود الفعلي.

---

## ملخص تنفيذي

المشروع فعليًا في حالة جيدة نسبيًا لمنصة جمعيات production: تصميم الـ webhook الخاص بـ Paymob محكم (HMAC بترتيب
حقول موثق، `FixedTimeEquals`، RowVersion + SaveChanges واحدة، فحوصات مطابقة مبلغ/عملة، منع إعادة استخدام
provider transaction id)، والـ authorization المركزي (`GroupAuthorizationGuard`) بيغطي IDOR بشكل جيد (404 بدل
403 للأغراب). لكن فيه عدد من المشاكل الحرجة والعالية الخطورة (تسريب أسرار فعلية في appsettings.json، مفتاح JWT
موجود بالفعل في الملف المتتبع بـ git، DataProtection keys في مسار غير دائم، تناقض 2FA token/claims، باگ الـ
double-slash في الفرونت، عدم وجود IntegrationTests فعليًا رغم الإشارة له، وغياب أي تعامل صريح مع توقيت
Africa/Cairo) لازم تتصلح قبل الإطلاق.

---

## 🔴 حرجة (Critical)

### C1. أسرار حقيقية مكشوفة في `appsettings.json` المتتبع بـ git
**الملف:** `src/Gam3eya.API/appsettings.json` (كامل الملف، أبرزها الأسطر 2-3، 12، 20-21، 26-33)
**التفاصيل:**
- `ConnectionStrings:DefaultConnection` معلّق عليه سطر يحتوي على **connection string حقيقي لقاعدة بيانات production
  على runasp.net** بما فيه اليوزر واسم قاعدة البيانات وكلمة سر واضحة (تم حذفها من المستند؛ كلمة السر القديمة تعتبر مسرّبة ويجب تغييرها).
- `JwtSettings:SecretKey` = `MH9RGpE2+ogxpwpWy+rq3zM03FJmOWtgWm0mR0eg+Kk=` — **مفتاح توقيع JWT فعلي**، أي حد شاف
  الملف يقدر يفبرك أي توكن بأي دور (بما فيها SuperAdmin) لأي مستخدم.
- `EmailSettings:SmtpPassword` = `htvh crzt gjvl fabg` — **Gmail App Password فعلي** لحساب `gam3eya.demo@gmail.com`
  (ملف `SECRETS.md` نفسه بيقول إن باسورد قديم اتشال قبل كده واتسرب، وده باسورد **تاني** لسه موجود في الملف).
- `Paymob:SecretKey` / `PublicKey` / `HmacSecret` — مفاتيح Paymob **test** فعلية، وIntegration IDs فعلية
  (5935778 / 5935822 / 5936905).
- `SuperAdmin:Password` = `P@$$w0rd` — باسورد سوبر أدمن واضح (حتى لو dev/test، ده بيتعارض مباشرة مع منطق
  `DataSeeder.SeedSuperAdminAsync` اللي بيرفض القيم الافتراضية/`REPLACE_WITH` عمدًا؛ القيمة دي مش placeholder
  فهتُقبل وتُستخدم فعليًا).

**لماذا حرجة:** هذا الملف **متتبّع بـ git** (لا يوجد `.git` في الأرشيف المرفوع، لكن `.gitignore` لا يستثنيه، ووجود
هذه القيم الحقيقية فيه يعني أنها تسربت بالفعل لأي نسخة تاريخية للمستودع، بما في ذلك أي push سابق). أي شخص يصل لهذا
المستودع (حتى خاص) يملك مفتاح JWT وقاعدة البيانات ومفاتيح الدفع.

**الحل المقترح:** نقل كل قيمة حساسة إلى User Secrets/متغيرات بيئة فورًا (المشروع نفسه فيه `SECRETS.md` يوثّق
الطريقة الصحيحة، لكن `appsettings.json` لم يُنظّف). **يجب اعتبار كل هذه القيم متسربة وتدويرها فعليًا بغض النظر عن
كونها test keys** (تغيير كلمة سر قاعدة البيانات، توليد JWT SecretKey جديد فيُبطل كل الجلسات الحالية، إلغاء الـ App
Password من إعدادات Google، وتوليد Paymob keys جديدة من اللوحة).

**➡️ محتاج قرار/فعل منك:** أنا هنضّف `appsettings.json` (يبقى فيه placeholders بس) وأجهّز
`appsettings.Production.example.json`، لكن **تدوير القيم الفعلية (كلمة سر DB، JWT key، Gmail app password، Paymob
keys) خطوة لازم تعملها إنت بنفسك** في لوحات التحكم المعنية، لأن دي بيانات حساب حقيقية مش حاجة أقدر أو ينبغي أعرفها
أو أغيّرها بدلًا منك.

---

### C2. تناقض توكن التحدي (2FA challenge token) مع مسار التحقق العادي من JWT
**الملفات:** `src/Gam3eya.Infrastructure/Identity/JwtService.cs` (الأسطر 115-146، 148-195)،
`src/Gam3eya.Infrastructure/DependencyInjection.cs` (`AddJwtAuthentication`, الأسطر 209-238)
**التفاصيل:** `GenerateTwoFactorChallengeToken` بيولّد JWT صالح موقّع بنفس مفتاح التوقيع، بنفس `Issuer`/`Audience`،
وبعمر (`TwoFactorChallengeExpiryMinutes`) — لكن **بدون أي claim للأدوار (roles)**، وبـ `sub` فقط + claim مخصص
`purpose=2fa_challenge`. المشكلة: `AddJwtBearer` (الـ middleware العام اللي بيتحقق من كل access token في كل
request) **لا يتحقق من `purpose` claim إطلاقًا** — فقط بيتحقق من `issuer/audience/lifetime/signingKey`. توكن
التحدي ده صالح لغويًا كـ Bearer token عادي طول مدة صلاحيته.

**الأثر الفعلي:** أي مستخدم فعّل 2FA ولسه ما دخلش الكود، توكن التحدي بتاعه (اللي المفروض بس يسمح بـ `POST
/api/auth/2fa/verify` أو `/2fa/resend`) هيقدر يُستخدم كـ `Authorization: Bearer` على **أي endpoint معلّم
`[Authorize]` بدون دور محدد** (مفيش roles claims فيه، فهيفشل بس على `[Authorize(Roles=...)]`)، طالما الـ
`ClaimTypes.NameIdentifier` مطابق. ده تجاوز فعلي لخطوة الـ 2FA على أغلب الـ endpoints العادية (المحفظة، الجروبات،
الأقساط، إلخ) لأنها كلها `[Authorize]` بدون تحديد دور.

**الحل المقترح:** فرض `purpose` claim صراحة في `AddJwtBearer` (عبر `OnTokenValidated` event) بحيث يُرفض أي توكن
فيه `purpose=2fa_challenge` إلا على الـ endpoints المخصصة له فقط، أو الأسهل: استخدام آلية منفصلة تمامًا لا تمر
عبر `JwtBearer` scheme العام (مثلاً short-lived opaque token مخزّن في جدول، بدل JWT كامل الصلاحية على نفس الـ
scheme).

---

### C3. مفاتيح DataProtection غير دائمة على بيئة الاستضافة (مؤكَّد من تقرير المستخدم)
**الملف:** لا يوجد استدعاء لـ `AddDataProtection()`/`PersistKeysToFileSystem`/`PersistKeysToDbContext` في أي مكان
بالمشروع (تحقّقت بالبحث الشامل في `src/`). ده يعني ASP.NET Core بيستخدم location افتراضي (على Windows:
`%LOCALAPPDATA%\ASP.NET\DataProtection-Keys` تحت حساب المستخدم اللي شغّل العملية على runasp.net).
**الأثر:** أي إعادة تشغيل/نشر جديد على استضافة runasp.net (اللي غالبًا بتغيّر مسار/بروفايل العملية بين النشرات)
تُبطل كل مفاتيح الحماية القديمة → **كل الـ Authentication cookies/tokens المحمية بواسطة Data Protection API
(مش الـ JWT نفسه، لكن أي حاجة تانية بتستخدم `IDataProtector` ضمنيًا زي بعض التوكنات في ASP.NET Identity: reset
password token، email confirmation token، phone change token) بتتوقف فجأة بعد كل نشر**. هذا يفسّر مباشرة أي شكوى
عن "لينكات نسيت كلمة السر بقت مش شغالة بعد نشر جديد".
**الحل المقترح:** `AddDataProtection().PersistKeysToFileSystem(مجلد دائم خارج مجلد النشر, ما بيتمسحش بين
النشرات)` أو `PersistKeysToDbContext<Gam3eyaDbContext>()` (الأخيرة أضمن على استضافة مشتركة زي runasp.net لأن
قاعدة البيانات هي أكثر شيء دائم متاح).

---

### C4. باگ `/api/v1//auth/refresh-token` (شرطتين) — مؤكَّد
**الملف:** `frontend/.env` و `frontend/.env.example` (`VITE_API_BASE_URL=https://.../api/v1/` بشرطة `/` نهائية) +
`frontend/src/lib/api.ts` السطر 136 (`` `${API_BASE_URL}/auth/refresh-token` ``).
**السبب:** `API_BASE_URL` بينتهي بـ `/` من متغير البيئة، والكود بيضيف `/auth/refresh-token` يدويًا (بدون تطبيع)،
فينتج `.../api/v1//auth/refresh-token` → الـ backend (مع `ApiVersionRouteConvention`) مش هيطابقه فيرجع 404، فدورة
تجديد الـ token بتفشل بالكامل، ويُسجَّل خروج المستخدم فورًا بمجرد انتهاء أول access token.
**ملاحظة:** كل باقي الـ endpoints بتتبعت عن طريق `api` (axios instance) اللي بياخد `baseURL` جاهز من axios، وaxios
بيطبّع الـ slashes المكرر تلقائيًا في أغلب الحالات — لكن استدعاء الـ refresh هنا بيستخدم `axios.post` مباشرة
(مش `api.post`) مع تركيب string يدوي، فمش بيستفيد من نفس التطبيع.
**الحل المقترح:**
1. طبيعة `API_BASE_URL` نفسها (حذف أي `/` زايدة في الآخر) في `api.ts` عند التعريف، بدل الاعتماد على شكل الـ env
   var.
2. استخدام `api.post('/auth/refresh-token', ...)` (نفس الـ instance) بدل `axios.post` بمسار مركّب يدويًا، عشان أي
   إصلاح تطبيع مستقبلي يتطبق تلقائيًا على كل الاستدعاءات.
3. (دفاع في العمق على الـ backend) إضافة route alias أو middleware بسيط يطبّع أي `//` مكرر في المسار قبل الـ
   routing، حسب طلبك في التعليمات.

---

## 🟠 عالية (High)

### H1. لا يوجد `dotnet-ef`/عملية migration آمنة موثّقة، والتطبيق بيعمل `MigrateAsync()` تلقائيًا عند كل إقلاع
**الملف:** `src/Gam3eya.API/Program.cs` الأسطر 185-212.
**التفاصيل:** كل مرة يقوم فيها التطبيق (production/staging) بينفّذ `dbContext.Database.MigrateAsync()` تلقائيًا،
بدون أي قفل توزيعي (distributed lock) يمنع تشغيل نفس الـ migration من أكثر من نسخة/instance في نفس اللحظة (مهم
لو runasp.net يوم ما يشغّل أكتر من instance، أو أثناء rolling deploy). كمان مفيش أي نسخة احتياطية تلقائية أو خطوة
تأكيد قبل تطبيق migration جديدة على production. هذا موثّق جزئيًا في `FIXES.md` كـ "مخاطرة مقبولة" لكن غير مناسب
لـ production حقيقي.
**الحل المقترح:** فصل تطبيق الـ migrations عن الإقلاع (خطوة CI/CD منفصلة `dotnet ef database update` أو توليد
سكريبت SQL `dotnet ef migrations script` يُراجَع ويُطبَّق يدويًا)، مع الإبقاء على `MigrateAsync()` فقط في بيئة
`Testing`/`Development` كما هو حاليًا مفيد لتسريع التطوير.

### H2. لا يوجد مشروع `Gam3eya.IntegrationTests` رغم الإشارة الصريحة له في الكود
**الملف:** `src/Gam3eya.API/Program.cs` الأسطر 189-196، 381-384 (تعليقات + `public partial class Program { }`
مُصدَّرة خصيصًا لهذا الغرض) — لكن لا يوجد فعليًا مجلد أو مشروع `Gam3eya.IntegrationTests` في `tests/` ولا في
`Gam3eya.sln`. الموجود فقط `tests/Gam3eya.PaymobTests` (43 اختبار وحدة، **غير مضاف لـ Gam3eya.sln أصلًا** — تعليق
داخل `Gam3eya.PaymobTests.csproj` بيقول ده متعمّد).
**الأثر:** بيئة `Testing` (`WebApplicationFactory` + InMemory DB) مُجهّزة بالكامل في `Program.cs` لكن **لا يوجد أي
اختبار تكامل فعلي يستخدمها** — يعني مسارات المصادقة، الـ webhook، الصلاحيات (IDOR)، دورة المحفظة، كلها بلا تغطية
تكامل حاليًا، فقط تغطية وحدة جزئية لـ Paymob.
**الحل المقترح:** جزء أساسي من المرحلة 6: إنشاء `tests/Gam3eya.IntegrationTests` فعليًا، وإضافته لـ
`Gam3eya.sln`، وربطه بـ CI.

### H3. `Idempotency-Key` غير مطلوب على بعض عمليات المال الحساسة رغم التوثيق العام
راجعت كل الـ controllers: `[Idempotent]` موجود صح على: `CreatePayment`, `InitiateGatewayPayment`,
`ReverseAt (payments/{id}/reverse)`, `wallet/top-up`, `wallet/pay-installment`, `wallet/withdraw`,
`payouts/{id}/pay|cancel|request-vodafone-cash`, `cash-payment-requests` (كل الأفعال), `subscriptions/checkout|cancel`.
**لكن** `AdminController` (`src/Gam3eya.API/Controllers/AdminController.cs`, الأسطر 219، 254، 290) بتاعت:
- `POST kyc/{verificationId}/review` (قبول/رفض توثيق KYC — مش مالي مباشر، أولوية أقل)
- `POST wallet/withdrawals/{withdrawalId}/review` (اعتماد/رفض سحب — **مالي مباشر**: لو الأدمن ضغط مرتين بسرعة أو
  حصل timeout وأعاد المحاولة، ممكن يترفض الطلب مرتين (غير خطير) لكن أهم من كده: لو تمت الموافقة (`Approved=true`)
  ثم أُعيدت المحاولة بنفس البيانات بعد أن أصبحت الحالة `Completed`، الكود الحالي في
  `ReviewWalletWithdrawalCommandHandler` بيرمي `ConflictException` بسبب فحص `Status != Pending` — وده **يحمي فعليًا
  من التنفيذ المزدوج حتى بدون Idempotency-Key**، فالمخاطرة هنا منخفضة عمليًا لكن غير متسقة مع باقي الـ endpoints)
- `POST wallet/top-ups/{topUpId}/review` (مراجعة شحن InstaPay يدوي — **مالي مباشر**، نفس الحماية عبر فحص الحالة
  موجودة على الأرجح في الـ handler المعني، يستحق تأكيد).

**الحل المقترح:** إضافة `[Idempotent]` لهذه الثلاثة اتساقًا مع بقية الـ endpoints المالية، حتى مع وجود حماية
state-machine كطبقة دفاع ثانية — التناسق نفسه قيمة (سهولة المراجعة، عدم الاعتماد فقط على فحص الحالة كخط دفاع
وحيد).

### H4. Kiosk (فوري) بيرسل بيانات billing وهمية (`"NA"`) بدل رقم/إيميل حقيقي — مطابق تمامًا لما ورد في الـ log
**الملف:** `src/Gam3eya.Infrastructure/PaymentGateway/PaymobDirectPaymentService.cs` السطر 159
(`phone_number = string.IsNullOrWhiteSpace(request.CustomerPhone) ? "NA" : request.CustomerPhone`) — وده مشترك
بين مسار المحفظة (wallet) ومسار الكشك (kiosk) لأن الاتنين بيمروا على نفس `PreparePaymentKeyAsync`.
**السبب المرجّح لخطأ 400 "An error has occured" في `/acceptance/payments/pay` لمسار الكشك تحديدًا:** بعض تكاملات
Paymob (وخصوصًا Kiosk/Aggregator) بترفض `billing_data.phone_number="NA"` كصيغة غير صالحة لرقم هاتف، بعكس بطاقة
الفيزا العادية اللي أحيانًا بتتساهل أكتر. الطلب صراحة يطلب "رقم مصري صحيح" لمسار الكشك تحديدًا وعدم إرسال `"NA"`.
**الحل المقترح:**
1. اجعل `CustomerPhone` **مطلوبًا فعليًا** (validation صريح على رقم مصري صحيح) قبل استدعاء `CreateKioskReferenceAsync`
   بدل السماح بالسقوط لـ `"NA"`.
2. تحسين التشخيص (مطلوب صراحة في التعليمات): تسجيل المرحلة (`stage`) + `IntegrationId` + `order_id` (لو
   الخطوة بعد إنشاء الـ order) + الـ HTTP status code + رسالة Paymob بعد إخفاء الأرقام — الكود الحالي في
   `PostAsync` (الأسطر 184-215) بيسجّل الـ `stage` والـ status لكن **مش بيسجّل `IntegrationId` ولا `order_id`**
   في نفس السطر، وده يصعّب الربط بين طلب فاشل معيّن وأي integration/order كان بيحاول يستخدمهم.
3. فحص عند الإقلاع (مطلوب صراحة): تحذير لو `KioskIntegrationId`/`WalletIntegrationId`/`IntegrationId` = 0 أو
   ناقص — موجود جزئيًا في `PaymobConfigurationDiagnostics` (يستحق مراجعة تفصيلية إن كان يغطي كل الحالات في مرحلة
   التنفيذ، لكن لم أجد فحصًا صريحًا لـ `KioskIntegrationId == 0` تحديدًا وقت الإقلاع نفسه في `Program.cs`).

### H5. `HandlePaymobWebhookCommand` لا يتحقق من `integration_id` الوارد مقابل الـ integration المتوقع للنوع
**الملف:** `src/Gam3eya.Application/Features/Payments/Commands/HandlePaymobWebhook/HandlePaymobWebhookCommand.cs`
(الدالة `PassesSettlementChecksAsync`, الأسطر 296-329، و`HandleWalletTopUpWebhookAsync` الأسطر 1006-1024).
**التفاصيل:** التحقق الحالي يقتصر على تطابق `amount_cents` و`currency` و"عدم إعادة استخدام provider transaction
id لمعاملة أخرى مكتملة". لا يوجد أي تحقق على `integration_id` نفسه (مثلاً: هل الـ webhook القادم فعلاً من
Integration المحفظة/الكارت/الكشك المتوقع لهذه المعاملة بالذات). هذا ليس ثغرة حرجة (الـ HMAC وحده كافٍ لإثبات
المصدر Paymob، والمبلغ/العملة يمنعان استبدال معاملة برخيصة)، لكنه فحص دفاعي إضافي رخيص التكلفة يمنع تضاربًا نظريًا
لو تم تسجيل نفس merchant_order_id بواسطة integration مختلف عن طريق الخطأ.
**الحل المقترح:** تخزين الـ `IntegrationId` المتوقع على كل صف `WalletTopUpTransaction`/`PaymentGatewayTransaction`
عند الإنشاء، ومقارنته اختياريًا بـ `info.IntegrationId` الوارد — تسجيل تحذير (وليس رفضًا صارمًا في البداية، تجنبًا
لكسر أي حالة مشروعة غير متوقعة) عند عدم التطابق.

### H6. `ReverseProxy:TrustedProxies/TrustedNetworks` غير مضبوط فعليًا في أي appsettings
**الملف:** `src/Gam3eya.API/appsettings.json` و `appsettings.Development.json` — القسم غير موجود إطلاقًا. الكود في
`Program.cs` (الأسطر 303-379) يتعامل بشكل صحيح مع غيابه (fail-safe: بدون قيمة = بدون تغيير سلوك، مع تحذير واضح في
اللوج) — لكن هذا التحذير سيظهر في كل تشغيل production على runasp.net، وبدون ضبطه، الـ per-IP rate limiter
(`AuthPolicy`) والـ HTTPS redirection بيشوفوا IP الخاص بالـ proxy مش IP العميل الحقيقي، مما يُبطل فعليًا حماية
brute-force على `/auth/login` (كل الزوار يشتركون في نفس الـ partition الخاص بـ IP الـ proxy).
**الحل المقترح:** تحديد IP/نطاق الـ proxy الفعلي المستخدم على runasp.net (runasp.net بيحط التطبيق خلف IIS/ARR
كـ reverse proxy على نفس السيرفر عادة، فالـ proxy IP هو `127.0.0.1`/`::1` غالبًا وليس شبكة خارجية) وضبط
`ReverseProxy:TrustedProxies: ["127.0.0.1", "::1"]` في `appsettings.Production.json`، مع توثيق طريقة التأكد من
القيمة الصحيحة (فحص `X-Forwarded-For` الفعلي في أول طلب حقيقي).

### H7. ترخيص MediatR 14.x قد يتطلب رخصة تجارية للمشاريع فوق حد إيراد معين
**الملف:** `Directory.Packages.props` (`MediatR` = `14.2.0`).
**التفاصيل:** ابتداءً من الإصدار 13، MediatR انتقل لنموذج ترخيص مزدوج (LuckyPennySoftware) — مجاني للاستخدام
الفردي/الشركات الصغيرة تحت حد إيراد معيّن ($5,000 آخر 12 شهر وقت كتابة هذا التقرير حسب موقع الرخصة)، ويتطلب رخصة
تجارية مدفوعة فوق هذا الحد. **هذا قرار عمل/قانوني وليس تقنيًا** — لا يمكنني تحديد إيرادات مشروعك أو الشراء نيابة
عنك.
**➡️ محتاج قرار منك:** إما (أ) تأكيد أن المشروع مؤهل للترخيص المجاني وشراء/تفعيل الرخصة إذا لزم، أو (ب) الرجوع
لآخر إصدار MediatR مفتوح تمامًا (12.x، مرخّص Apache 2.0) كبديل آمن قانونيًا دون تكلفة. **لن أتخذ هذا القرار
نيابة عنك** — فقط أنفّذ الخيار اللي تحدده.

### H8. لا يوجد تعامل صريح مع توقيت Africa/Cairo في أي مكان بالمشروع
**الملفات:** بحثت في كامل `src/*.cs` عن `TimeZoneInfo`/`Africa/Cairo` — **لا توجد أي نتيجة**. كل التواريخ
(`DateTime.UtcNow`) تُخزَّن UTC بشكل صحيح ومتسق، لكن **لا يوجد أي تحويل عرض صريح لتوقيت القاهرة** لا في الـ backend
(لو فيه أي تقرير/PDF/إيميل بيعرض وقت) ولا في الـ frontend (`frontend/src/lib/utils.ts`، `formatDate`/`formatDateTime`
بيستخدموا `Intl.DateTimeFormat` بدون تمرير `timeZone: 'Africa/Cairo'` صراحة — يعتمدون ضمنيًا على توقيت جهاز/متصفح
المستخدم، وهو ما يتطابق مع Africa/Cairo فقط بالصدفة إن كان المستخدم فعليًا في مصر بنفس إعداد نظامه).
**الأثر العملي:** أي مستخدم بمتصفح مضبوط على توقيت مختلف (VPN، جهاز مُعاد ضبطه، مستخدم خارج مصر) هيشوف تواريخ
استحقاق/دفع مُزاحة عن التوقيت الفعلي المقصود. كذلك أي إيميل أو PDF إيصال يُولَّد من الـ backend (`ReceiptPdfService`,
`ReportExportService`, `EmailService`) يحتاج تأكيد إن التواريخ بداخله UTC خام بدون تحويل.
**الحل المقترح:** تحويل صريح لـ `Africa/Cairo` في نقطة العرض (frontend `Intl.DateTimeFormat(..., { timeZone:
'Africa/Cairo' })`) وفي أي مكان بالـ backend يُولّد نصًا يقرأه المستخدم مباشرة (PDF/إيميل/تقارير).

---

## 🟡 متوسطة (Medium)

### M1. تحذيرات EF Core الخاصة بـ Global Query Filters (Group ← Guarantor / PaymentGatewayTransaction، Payout ← PayoutGatewayTransaction)
**الملفات:**
`src/Gam3eya.Infrastructure/Persistence/Gam3eyaDbContext.cs` (فلاتر الحذف الناعم، الأسطر 66-107)،
`src/Gam3eya.Infrastructure/Persistence/Configurations/GuarantorConfiguration.cs` (Required FK لـ `Group`، بلا
فلتر مطابق على `Guarantor` نفسها)،
`src/Gam3eya.Infrastructure/Persistence/Configurations/PaymentGatewayTransactionConfiguration.cs` (نفس الحالة مع
`Group`)،
`src/Gam3eya.Infrastructure/Persistence/Configurations/PayoutGatewayTransactionConfiguration.cs` (Required FK لـ
`Payout`، و`Payout` عندها فلتر حذف ناعم، بينما `PayoutGatewayTransaction` لأ).
**السبب الفني:** `Group` و`Payout` عندهم `HasQueryFilter(x => !x.IsDeleted)`. `Guarantor.Group`,
`PaymentGatewayTransaction.Group`, و`PayoutGatewayTransaction.Payout` كلهم required navigations (`OnDelete
.Restrict`, غير Nullable) لكيانات فيها فلتر، بينما الكيانات التابعة (`Guarantor`, `PaymentGatewayTransaction`,
`PayoutGatewayTransaction`) **مفيهاش فلتر مطابق خاص بيها**. EF Core يصدر تحذير build-time بخصوص هذا التناقض لأنه
قد يعني أن استعلامًا على `Guarantor` مباشرة (بدون المرور عبر `Group`) قد يُرجع صفوفًا مرتبطة بمجموعة محذوفة
منطقيًا (soft-deleted) دون أن يعرف المستدعي ذلك — وهذا سلوك "قد يكون غير مقصود" وليس بالضرورة خطأ فعلي، لكنه
يستحق قرارًا صريحًا.
**الحل المقترح (سيُطبَّق في مرحلة لاحقة، ليس الآن):** الخيار الأنسب غالبًا هو إضافة نفس فلتر الحذف الناعم على
هذه الكيانات الثلاثة أيضًا (عبر التنقل: `builder.HasQueryFilter(g => !g.Group.IsDeleted)` أو ما يعادلها)، بحيث
يختفي أي `Guarantor`/`PaymentGatewayTransaction`/`PayoutGatewayTransaction` تلقائيًا إذا حُذفت مجموعته/صرفه
الأصل منطقيًا — وهو على الأرجح السلوك المقصود فعلاً (لا معنى لعرض ضامن أو معاملة دفع لمجموعة محذوفة). سيتم التحقق
أولًا هل فعليًا يحدث حذف ناعم لـ `Group`/`Payout` في أي مسار عمل حالي قبل التطبيق، لضمان عدم إخفاء صفوف بصمت خلافًا
لتعليمات المهمة.

### M2. مراجعة السحب/الشحن اليدوي في `AdminController` بلا Idempotency-Key (تفصيل H3)
مُدرجة تفصيليًا أعلاه في H3، تصنيفها الفعلي أقرب لمتوسطة لوجود حماية state-machine بديلة، لكن تستحق الإصلاح
للاتساق.

### M3. عدم وضوح استراتيجية معالجة تسجيل push token / وصول المستخدم المجهول لبعض الـ endpoints
`NotificationsController` عندها اثنين `[AllowAnonymous]` (`push/vapid-public-key` و`push/subscriptions`
`DELETE`، السطور 71-72، 102-103). الأول منطقي (المفتاح العام ليس سريًا). لكن `DELETE push/subscriptions` بدون
مصادقة **يحتاج تأكيد أن جسم الطلب يحمل identifier كافٍ ومُتحقق منه** (endpoint أو token الاشتراك نفسه) بدل الاعتماد
على `userId` من الـ claims (غير موجود هنا لأنه AllowAnonymous) — يحتاج قراءة handler الأمر المرتبط للتأكد أن
الحذف مقيّد فعليًا بمعرف اشتراك الدفع (subscription endpoint URL) وليس بأي معرف يمكن تخمينه.
**سيُراجع بالتفصيل في مرحلة الأمان (4) قبل أي تعديل.**

### M4. لا يوجد Health Check اختياري للتحقق من الوصول لـ Paymob
مطلوب صراحة في التعليمات (5ب): `/health/ready` حاليًا يتحقق فقط من قاعدة البيانات (`DatabaseHealthCheck`). لا
يوجد فحص اختياري (منفصل tag، لا يجب أن يُسقط `/health/ready` العام) لإمكانية الوصول لـ Paymob.

### M5. لا يوجد Polly (retry/circuit-breaker) صريح حول نداءات Paymob الخارجية
كل من `PaymobPaymentGatewayService` و`PaymobDirectPaymentService` يعتمدان فقط على `HttpClient.Timeout = 30s`
المضبوط في `DependencyInjection.cs` بدون أي `AddResilienceHandler`/Polly. هذا مقبول جزئيًا لأن منطق "إعادة
المحاولة الأعمى لعملية دفع" خطر فعلاً (تحذير التعليمات نفسه)، لكن غياب أي circuit breaker يعني أن انقطاع Paymob
المؤقت سيُبطئ كل طلب مستخدم يحاول الدفع بمهلة 30 ثانية كاملة لكل محاولة، بدل أن يفشل بسرعة بعد عدة محاولات متتالية
فاشلة.

### M6. لا يوجد فحص واضح لتطابق rounding/scale المبلغ عبر كامل النظام
كل مكان يحسب `amount_cents` يستخدم نفس الصيغة (`Math.Round(amount * 100m, MidpointRounding.AwayFromZero)`) بشكل
متسق فعليًا (تحققتُ من 4 مواضع مطابقة تمامًا) — وهذه نقطة إيجابية، ليست مشكلة، لكنها تستحق أن تُستخرج لدالة/ثابت
مشترك بدل التكرار الحرفي أربع مرات، لتقليل خطر انحراف مستقبلي.

### M7. `CachingBehaviour` سليم حاليًا، لكن بلا حارس صريح يمنع Cache Key مُشترك بين المستخدمين
`ICacheableQuery` مُطبَّق حاليًا فقط على `GetPlansQuery` (بيانات عامة غير خاصة بمستخدم — استخدام آمن). لا توجد
مشكلة فعلية اليوم، لكن التعليمات تطلب صراحة "التأكد إن CachingBehaviour مايخزّنش بيانات خاصة بمستخدم"، والحارس
الوحيد الحالي هو الانضباط اليدوي لأي مطوّر مستقبلي لا يُطبّق `ICacheableQuery` على استعلام يحتوي بيانات خاصة.
**مقترح:** إضافة تعليق تحذيري صريح + مراجعة كود (code review checklist item) بدل تغيير كود فعلي الآن، ما لم يظهر
استخدام فعلي خاطئ.

---

## 🟢 منخفضة (Low)

### L1. `.editorconfig` يعطّل `IDE0290` (primary constructors) لعموم الحل
قرار أسلوبي موثّق ومبرَّر في `FIXES.md` (البند 8) — لا حاجة لتغييره ما لم تطلب إنت ذلك.

### L2. تعليقات تحذيرية داخل `Directory.Packages.props` تفيد بعدم التأكد من كون بعض الإصدارات (Redis caching
packages، WebPush) هي الأحدث فعليًا، لعدم توفر وصول NuGet وقت كتابتها
هذه نفس القيد البيئي الذي واجهته أنا في هذه الجلسة (راجع الملاحظة أعلى الملف) — يحتاج تشغيل `dotnet list package
--outdated` و`--vulnerable` من بيئة لديها وصول حقيقي لـ NuGet، وتحديث النسخ تبعًا لذلك.

### L3. رسائل تسجيل بعض العمليات الإدارية (`AuditLogsController`) لم أراجع تفاصيلها الكاملة بعد
سيُراجَع بالتفصيل ضمن مرحلة الأمان (سجل من/متى للسحب والصرف، البند المطلوب صراحة في التعليمات).

---

## بنود تحتاج فحصًا أعمق في مرحلة التنفيذ (لم تُستنفد بالكامل في هذا الفحص القرائي بسبب حجم الكود)

هذه ليست "مشاكل مؤكدة" بل نقاط لازم تُراجَع بعمق أكبر أثناء التنفيذ الفعلي للمراحل 3-6، لتجنّب الادعاء بفحص شيء لم
أُكمله فعليًا:

- **كل استعلامات N+1 المحتملة** عبر الـ 264 ملف في `Gam3eya.Application/Features` — راجعت عيّنة (Payments,
  Wallet, Webhook) ووجدتها منضبطة (`AsNoTracking`, `Include` مدروس)، لكن لم أراجع كل الـ Queries (التقارير،
  الداشبورد، الـ Cycles، الضامنين) سطرًا بسطر.
- **صحة كل الـ FluentValidation validators** (وجود validator لكل Command/Query) — راجعت عيّنة كبيرة، لم أُعِد عدّ
  كل الـ 264 ملف مقابل كل validator.
- **رفع الملفات (KYC، الأفاتار):** لم أراجع بعد تفصيليًا فحص magic bytes/نوع الملف الحقيقي (مقابل الاعتماد فقط
  على امتداد الاسم أو `Content-Type` المُرسل من العميل) في `KycController`/`LocalKycDocumentStorageService`.
- **صلاحيات الضامنين (Guarantors) وIDOR الخاص بها تحديدًا** — راجعت `GroupAuthorizationGuard` العام، لكن لم أتتبع
  كل Handler في `Features/Guarantors` بالتفصيل الكامل.
- **منطق الأقساط الجزئية والتأخير** (`InstallmentStatusCalculator`) — لم أقرأ الملف الفعلي بعد.
- **صلاحية IP-based rate limiting الحالية** (بيانات ثابتة 120/دقيقة عام + 10/دقيقة auth) — كافية كنقطة بداية، لكن
  لا يوجد rate limiting منفصل صراحة على "بدء الدفع" (`gateway/paymob/initiate`, `wallet/top-up`) كما تطلب
  التعليمات صراحة — يحتاج إضافة policy مخصصة.

---

## نقاط إيجابية موجودة بالفعل (لتفادي "إصلاح" شيء سليم أصلًا)

- HMAC verification: ترتيب حقول موثّق ومطابق لتوثيق Paymob، `CryptographicOperations.FixedTimeEquals` مُستخدم
  صح، رفض صريح عند غياب `HmacSecret`.
- Webhook idempotency: RowVersion + SaveChanges واحدة + فحص حالة مسبق + معالجة `DbUpdateException` بإعادة قراءة
  الحالة الفعلية بدل الافتراض الأعمى.
- منع تكرار Provider Transaction ID عبر الجداول الثلاثة (محفظة/اشتراك/دفعة مجموعة).
- الرصيد لا ينزل تحت الصفر: `CK_Wallets_Balance >= 0` على مستوى قاعدة البيانات + فحص تطبيقي مطابق في
  `WalletLedger.ApplyAsync`.
- IDOR: نمط 404-بدل-403 للأغراب مطبَّق بشكل مركزي وواعٍ في `GroupAuthorizationGuard`/`PaymentLookupGuard`.
- Idempotency-Key محرك عام (`IdempotencyService`) مطبَّق بشكل صحيح تقنيًا (unique constraint + تعامل مع السباق).
- الـ ExceptionHandlingMiddleware لا يُسرّب `StackTrace` أو رسائل استثناء داخلية للعميل (يعرض رسالة عامة فقط
  للاستثناءات غير المتوقعة، ورسائل مُعدَّة يدويًا للمتوقعة).
- `SecureHeadersMiddleware` يضبط `X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy`,
  `Permissions-Policy` بالفعل (ناقص فقط CSP/HSTS الأدق، انظر مرحلة الأمان القادمة).
- كل الأدوار محددة صراحة على مستوى الـ Controller (`[Authorize]` أو `[Authorize(Roles=...)]`) بلا استثناء واحد
  غير مُبرَّر لاحظته.
- Rounding موحّد لـ `amount_cents` عبر كل مسارات الدفع (نفس الصيغة حرفيًا في 4 مواضع منفصلة).

---

## الخلاصة والخطوة التالية

هذا الفحص (المرحلة 1) **قراءة فقط ولم يُعدَّل أي ملف**. قبل بدء المرحلة 2 (الإصلاحات)، محتاج توضيح منك على النقاط
في قسم "محتاج مدخلات مني" بالأسفل — تحديدًا قرار MediatR (H7) والقيد البيئي الخاص بالبناء/الاختبار المحلي.

## محتاج مدخلات مني (حتى الآن)

1. **تدوير الأسرار المتسربة فعليًا** (C1): كلمة سر قاعدة بيانات runasp.net، JWT SecretKey جديد، Gmail App
   Password جديد، مفاتيح Paymob (test على الأقل، وأي مفاتيح live لو استُخدمت بنفس النمط) — أنا هنضّف الملفات،
   لكن التدوير الفعلي في لوحات التحكم لازم يتم منك.
2. **قرار MediatR (H7):** رخصة تجارية مدفوعة، أو الرجوع لإصدار 12.x مفتوح الترخيص؟
3. **IP/نطاق الـ reverse proxy الفعلي على runasp.net** (H6) لضبط `ReverseProxy:TrustedProxies` بدقة — هل تعرف
   القيمة الفعلية، أم أضبطها كافتراض معقول (`127.0.0.1`, `::1`) وتتأكد منها إنت بعد النشر؟
4. **تأكيد تشغيل `dotnet build`/`dotnet test` محليًا بعد كل مرحلة** (القيد البيئي أعلى الملف) — إما تشغّلها إنت
   وترسل لي النتيجة، أو تتيح لي لاحقًا بيئة فيها وصول SDK/NuGet فعلي.
