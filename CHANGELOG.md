# Changelog

كل التغييرات في هذا الملف موجودة على فرع `prod-hardening`. التنسيق: أحدث
حاجة فوق. راجع `FINAL_REPORT.md` (عند اكتماله) للتفاصيل الكاملة ولائحة
"محتاج مدخلات مني".

## [Unreleased] - prod-hardening

### أُصلح
- **أمان حرج:** توكن تحدي الـ 2FA كان يمكن استخدامه كـ Bearer token عادي
  على أي `[Authorize]` بدون دور محدد بسبب auto-mapping افتراضي لـ claim
  الـ `sub`. أُضيف رفض صريح له في `AddJwtAuthentication`.
- **أمان:** كشف إعادة استخدام الـ Refresh Token (token reuse detection) -
  تقديم توكن مُلغى سابقًا يُعلّق كل جلسات المستخدم فورًا.
- **باگ:** `/api/v1//auth/refresh-token` (شرطتين) بسبب `VITE_API_BASE_URL`
  المنتهي بـ `/` - أُصلح في الفرونت (تطبيع القيمة) ودفاعيًا في الـ backend
  (تطبيع أي `//` مكررة في المسار).
- **مدفوعات:** رسائل عربية مفصّلة لفشل محفظة الموبايل بدل رسالة عامة واحدة.
- **مدفوعات:** الكشك (فوري) بقى يطلب رقم موبايل مصري صحيح إلزاميًا بدل
  إرسال `"NA"` لـ Paymob، مع تحسين تسجيل الأخطاء (IntegrationId/OrderId).
- **بيانات:** إضافة فحص إقلاع يحذّر لو `Paymob:WalletIntegrationId` أو
  `Paymob:KioskIntegrationId` = 0.
- **بيانات:** تحذيرات EF Core الخاصة بفلاتر الحذف الناعم (Global Query
  Filters) على `Guarantor`، `PaymentGatewayTransaction`،
  `PayoutGatewayTransaction` - أُضيفت فلاتر مطابقة لكيان الأصل.
- **تشغيل:** الأفاتار المفقود (`/uploads/avatars/...` 404) - أُضيف مسار
  تخزين دائم قابل للضبط (`Storage:AvatarsRootPath`) وصورة افتراضية بدل
  404 خام عند غياب الملف.
- **تشغيل:** مفاتيح DataProtection - أُضيف مسار تخزين دائم قابل للضبط
  (`Storage:DataProtectionKeysPath`) بدل الاعتماد على مسار افتراضي غير
  دائم على استضافة runasp.net.
- **أمان حرج:** إزالة كل الأسرار الحقيقية من `appsettings.json`
  (connection string، JWT key، Gmail password، مفاتيح Paymob، باسورد
  السوبر أدمن) واستبدالها بـ placeholders.

### أُضيف
- `ReverseProxy:TrustedProxies`/`TrustedNetworks` بقيمة افتراضية معقولة
  لـ runasp.net (`127.0.0.1`, `::1`).
- `Storage` section جديدة في appsettings (AvatarsRootPath،
  DataProtectionKeysPath).
- `AUDIT.md` - فحص شامل لجاهزية المشروع للإنتاج.
- `README.md` (هذا الملف على مستوى الجذر).
- اختبارات جديدة لفحوصات إعداد Paymob (Wallet/Kiosk/InstaPay integration
  ids).

## [Unreleased] - المرحلة 4 (تقوية الأمان)

### راجعته ووجدته سليم بالفعل (بدون تغيير)
- JWT: مفتاح من الإعدادات، تحقق issuer/audience/lifetime، تخزين refresh
  token مُهشّر، إلغاء عند تغيير كلمة السر/الخروج/تعطيل الحساب.
- الصلاحيات: كل controller عليه `[Authorize]` صريح (أو `[Authorize(Roles=...)]`)، بلا استثناء.
- CORS: مقصور على نطاقات من الإعدادات، بدون `AllowAnyOrigin` مع credentials.
- Swagger: معطّل تلقائيًا خارج Development.
- HSTS: مفعّل خارج Development.
- سياسة كلمة المرور وقفل الحساب: 8 أحرف + رقم + كبير + صغير، قفل 15 دقيقة
  بعد 5 محاولات فاشلة.
- Payout state machine: صلاحيات + آلة حالات + منع صرف مزدوج + سجل تدقيق —
  محكم بالفعل.

### أُصلح/أُضيف
- **Rate limiting على بدء الدفع:** لم يكن موجودًا إطلاقًا على
  `gateway/paymob/initiate`، `wallet/top-up` (وكل مساراته الفرعية:
  mobile-wallet, fawry, instapay/reference), و`pay-installment`. أُضيفت
  policy جديدة `payment-initiation` (15 طلب/دقيقة لكل مستخدم).
- **رفع الملفات - magic bytes:** كان التحقق مقتصر على `Content-Type`
  المُرسل من العميل (قابل للتزييف بسهولة). أُضيف
  `Gam3eya.Domain.Common.ImageFileSignature` يتحقق من البايتات الفعلية
  لأول بايتات الملف (JPEG/PNG/WEBP) مقابل النوع المُعلن، وطُبّق على رفع
  الأفاتار (`UploadProfilePictureCommand`) ووثائق KYC
  (`SubmitKycVerificationCommand`)، مع اختبارات وحدة تغطي حالة "ملف PNG
  باسم JPEG" و"ملف HTML متنكر كصورة".

### ملاحظة للمتابعة (لم تُنفَّذ - تحتاج migration/قرار)
- حماية OTP من التخمين تعتمد حاليًا فقط على rate limiting بالـ IP على
  مستوى `AuthController` بالكامل (10 طلبات/دقيقة) - كافي كخط دفاع أول، لكن
  عدّاد محاولات صريح لكل (مستخدم + كود) يحتاج عمود جديد في قاعدة البيانات
  (migration) لسه ما تعملتش هنا لنفس سبب القيد البيئي (بدون أدوات EF
  للتحقق من migration مكتوبة يدويًا).

### لم يُغيَّر بعد (قرار مطلوب من المستخدم)
- ترخيص MediatR 14.x (تجاري محتمل) - راجع AUDIT.md البند H7.

## [Unreleased] - المرحلة 8 (الجاهزية للنشر)

### أُضيف
- `DEPLOYMENT.md`: استراتيجية الترحيل (بدون auto-migrate أعمى)، خطوات النشر
  على runasp.net، قائمة تحويل Paymob للحي الكاملة، خطة تراجع، ملاحظات نسخ
  احتياطي/استعادة.
- `.github/workflows/ci.yml`: بناء + اختبارات (المشروعين) + `dotnet format
  --verify-no-changes` + فحص ثغرات (`dotnet list package --vulnerable`،
  بيفشل الـ build لو لقى حاجة) + lint/build للفرونت. **لم يُشغَّل فعليًا
  في أي CI حتى الآن** - أول تشغيل حقيقي له هيكون أول تحقق فعلي منه.
- `FINAL_REPORT.md`: ملخص شامل للجلسة كلها، المخاطر المتبقية، قائمة فحص
  قبل الإطلاق، وقائمة "محتاج مدخلات مني" النهائية المجمّعة من كل المراحل.

## [Unreleased] - المرحلة 7 (تكامل الفرونت)

### أُصلح
- **باگ حقيقي في رابط العودة من Paymob:** `Paymob:RedirectionUrl` (القيمة
  الافتراضية/الإنتاجية) بيشير لـ `/payments/callback`، لكن الـ router في
  الفرونت (`App.tsx`) **معرّفش المسار ده أصلًا** - الصفحة الفعلية اسمها
  `/payments/gateway/result`. المعنى العملي: عضو بيدفع قسط بالكارت (أو
  Paymob checkout العام، عكس شحن المحفظة والاشتراكات اللي بتحدد رابط
  عودة خاص بيها) وبيرجع من Paymob، كان هيوصل لصفحة غير موجودة بدل صفحة
  تأكيد الدفع (`GatewayPaymentResultPage`) - يعني تأثير مباشر على أهم
  مسار دفع في التطبيق (دفع قسط الجمعية). الدفعة نفسها كانت هتكتمل عن
  طريق الـ webhook غير المتزامن، لكن العضو مكانش هيشوف أي تأكيد فوري.
  أُضيف alias route لنفس الصفحة بدل تغيير `RedirectionUrl` نفسه (اللي
  محتاج تنسيق مع إعداد Paymob Dashboard كمان لو اتغيّر).

### راجعته ووجدته سليم بالفعل (بدون تغيير)
- دورة الـ 401 → refresh → إعادة الطلب الأصلي → تسجيل خروج فقط عند فشل
  الـ refresh: مصمّمة صح فعلًا (single-flight queue، استثناء مسارات
  auth من إعادة المحاولة، معالجة الطلبات المتزامنة أثناء الـ refresh).
- صفحة نتيجة الدفع (`GatewayPaymentResultPage`): حالات تحميل/خطأ/نجاح/فشل
  واضحة، رسائل عربية، بدون أي كشف لأخطاء السيرفر الخام، وتأكيد الـ
  redirect عبر HMAC نفس منطق الـ webhook.
- `getErrorMessage`: استخراج رسالة عربية موحّدة من استجابة الـ API في كل
  مكان، بدون تسريب تفاصيل تقنية.
- تخزين التوكن في localStorage - قرار معماري قائم، مش هغيّره من غير طلب
  صريح (تغييره لـ httpOnly cookies يحتاج CSRF protection كامل على
  الـ backend كمان - تغيير كاسر كبير).

## [Unreleased] - المرحلة 6 (الاختبارات)

### أُضيف
- **مشروع `tests/Gam3eya.IntegrationTests` جديد بالكامل** (كان مفقودًا
  تمامًا رغم الإشارة له في `Program.cs` - راجع AUDIT.md H2)، باستخدام
  `WebApplicationFactory<Program>` + EF Core InMemory بدل SQL Server
  الحقيقي (`CustomWebApplicationFactory`). يغطي:
  - `AuthenticationFlowTests`: تسجيل الدخول، تجديد التوكن (rotation)،
    **وكشف إعادة استخدام الـ refresh token** (تقديم توكن مُستخدم قبل كده
    يرفض الطلب ويُلغي الجلسة بالكامل).
  - `WalletIdorTests`: عضو تاني مايقدرش يشوف عملية شحن محفظة عضو غيره
    بالـ id (404 مش 403)، وطلب بدون توكن على endpoint محمي يترفض.
  - `WebhookSecurityTests`: توقيع Paymob المفقود/المزوّر يترفض (401)،
    والتوقيع الصحيح يعدّي فحص HMAC (بدون افتراض سلوك المعالجة الكاملة).
  - `ValidationTests`: مدخلات غير صحيحة (إيميل فاسد، جسم طلب فاضي، مبلغ
    شحن = صفر) بترجع 400 منظّم بدل خطأ عام.
  - يستخدم حسابات العرض التوضيحي المزروعة (`member1@gam3eya.demo` إلخ)
    بدل تسجيل مستخدم جديد كامل، لتفادي تعقيد OTP غير اللازم لهذه الاختبارات.

⚠️ **لم يُشغَّل فعليًا في هذه البيئة** (بدون .NET SDK/NuGet - نفس القيد
البيئي طوال الجلسة). كل مسار/DTO/شكل استجابة اتراجع يدويًا بعناية مقابل
الكود الفعلي (بما في ذلك اكتشاف وتصحيح أن `[Idempotent]` على
`wallet/top-up` يتطلب هيدر `Idempotency-Key` قبل ما توصل الطلبات لمنطق
التحقق من المدخلات)، لكن **التأكيد النهائي بتشغيل `dotnet test` لازم
يكون عندك**.

### لم يُنفَّذ (نطاق أوسع من الوقت المتاح)
- اختبار end-to-end كامل لنجاح الـ webhook (idempotency الفعلي: استلام
  نفس الإشعار مرتين ما يزودش الرصيد) - يحتاج تجهيز صف معاملة يطابق تمامًا
  amount/currency/integration_id المتوقعين، وده أدق من إني أخمّنه بدون
  تشغيل فعلي. الأولوية القادمة لأي جلسة تقدر تبني وتشغّل فعليًا.
- اختبارات الأقساط/التأخير الكاملة (`CairoTimeTests`/`MoneyConversionTests`
  في `Gam3eya.PaymobTests` بيغطوا منطق الحساب الخالص، لكن مفيش اختبار
  تكامل لدورة قسط كاملة عبر الـ API).

## [Unreleased] - المرحلة 5 و5ب (البيانات، الأداء، المراقبة)

### أُصلح/أُضيف
- **الأداء:** أُضيف `.AsNoTracking()` لـ 40 استعلام قراءة (من أصل 52 كانوا
  ناقصينها) بعد التأكد إن كل ملف منها لا يستدعي `SaveChangesAsync` (قراءة
  خالصة). الـ 12 الباقية بتستخدم أنماط مختلفة (`FindByIdAsync` مثلًا) وتأثيرها أقل.
- **indexes:** أُضيف unique filtered index على `ProviderTransactionId` في
  الجداول الأربعة (PaymentGatewayTransaction، PayoutGatewayTransaction،
  SubscriptionPaymentTransaction، WalletTopUpTransaction) - **يحتاج
  migration جديدة**، وقبل تطبيقها لازم تتأكد مفيش قيم مكررة حاليًا في
  الإنتاج (استعلام مرفق في تعليمات الـ commit).
- **الخدمات الخلفية:** فترات الـ polling للسبع خدمات كلها بقت قابلة
  للضبط عبر قسم `BackgroundJobs` في appsettings (بدل ثوابت مبرمجة)، بنفس
  القيم الافتراضية الحالية بالظبط - مفيش تغيير سلوك إلا لو ضبطتها بنفسك.
- **اللوجات:** أُضيف `CorrelationId` (نفس `TraceIdentifier`/`traceId` اللي
  بيرجع في رسائل الخطأ) كخاصية منتشرة في كل سطر لوج خلال الطلب الواحد
  (Serilog LogContext)، مع تحديث الـ output template ليعرضه فعليًا.
- **فشل سريع عند الإقلاع:** لو `JwtSettings:SecretKey` أو
  `ConnectionStrings:DefaultConnection` لسه على قيمة placeholder في
  Production/غير Development، التطبيق يرفض الإقلاع برسالة واضحة بدل ما
  "يشتغل" بإعداد غير آمن أو غير شغّال.
- **Health check اختياري لـ Paymob:** `GET /health/paymob` (tag منفصل
  "diagnostics"، غير مرتبط بـ `/health/ready` نهائيًا حتى لا يتأثر توجيه
  الترافيك بانقطاع Paymob). فحص وصول شبكي بسيط، مش نداء API حقيقي (Paymob
  مفيهوش endpoint موثّق للـ ping بدون مفتاح حقيقي).

### لم يُنفَّذ (يحتاج حزمة NuGet جديدة - نفس قيد البيئة)
- Polly (retry/circuit-breaker) لنداءات Paymob الخارجية: يحتاج حزمة جديدة
  (`Polly` أو `Microsoft.Extensions.Http.Resilience`) غير موجودة حاليًا في
  المشروع، ومقدرش أتحقق من توافقها بدون وصول NuGet في هذه البيئة. تفادي
  التنفيذ اليدوي بدون Polly تحديدًا في مسار الدفع لتجنب أي خطأ في منطق
  retry على عملية غير idempotent.

### محتاج مدخلات منك (ملاحظة جديدة)
- **لا يوجد أي تحقق من تفرّد رقم الهاتف بين المستخدمين** - لا على مستوى
  قاعدة البيانات ولا في التسجيل. لم أضِف قيدًا لأن ده ممكن يكون قرار
  تصميم متعمد (أو يكسر بيانات موجودة لو فيه تكرار حاليًا). قولّي هل ده
  مقصود، ولو لأ هضيف تحقق + migration.

## [Unreleased] - المرحلة 3 (المدفوعات والفلوس)

### أُصلح
- **تزامن:** أضيف `RowVersion` على `WalletWithdrawalRequest` + معالجة
  `DbUpdateConcurrencyException` في `ReviewWalletWithdrawalCommandHandler`
  لمنع استرداد مبلغ سحب مرفوض مرتين عند تزامن طلبين. **يحتاج migration
  جديدة قبل النشر** - راجع تعليمات الـ commit.
- **اتساق:** `[Idempotent]` على مراجعة السحب/الشحن اليدوي في `AdminController`.
- **جودة كود:** توحيد منطق تحويل المبلغ لـ `amount_cents` (كان مكرر حرفيًا
  في 4 أماكن) في `Gam3eya.Domain.Common.MoneyConversion` + اختبارات وحدة.
- **توقيت:** الفرونت بقى يعرض كل التواريخ بتوقيت `Africa/Cairo` صراحة بدل
  الاعتماد الضمني على توقيت جهاز المستخدم (`formatDate`, `formatDateTime`,
  `toInputDate`).

### أُضيف
- `GET /api/admin/wallet/reconciliation` - تقرير مطابقة بين رصيد كل محفظة
  ومجموع سجل عملياتها (المفروض يرجع فاضي دايمًا).

### أُصلح (تابع)
- **منطق التأخير:** الأقساط كانت بتتحول لـ "متأخر" (Overdue) من لحظة منتصف
  ليل UTC في يوم الاستحقاق - وده فعليًا الساعة 2 أو 3 صباحًا بتوقيت
  القاهرة، يعني العضو بيتحسب متأخر من نص الليل تقريبًا رغم إن يوم
  الاستحقاق نفسه لسه ما خلصش بتوقيته المحلي. أُضيف `Gam3eya.Domain.Common.CairoTime`
  ليحسب "هل اليوم بتوقيت القاهرة عدّى يوم الاستحقاق فعلًا" بدل المقارنة
  المباشرة بـ UTC، وطُبّق في `InstallmentStatusCalculator` و
  `MarkOverdueInstallmentsCommand` (الاثنين كانا بيستخدموا نفس المقارنة
  الخاطئة). اختبارات وحدة جديدة تغطي الحالة الحدّية بالظبط.
- **مراجعة Payout state machine:** تأكدت إن `PayPayoutCommandHandler` و
  `CancelPayoutCommandHandler` محكمين بالفعل (صلاحيات، فحص حالة، منع صرف
  مزدوج عبر أكتر من Payout لنفس الدورة، RowVersion + سجل تدقيق) - لا يوجد
  تغيير مطلوب هنا.
