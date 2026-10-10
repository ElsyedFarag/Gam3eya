# إصلاحات أخطاء الـ Console

## 1. رفع الملفات كان بيرجّع 415 (Unsupported Media Type)
`POST /api/v1/kyc/me/submit` و `POST /api/v1/users/me/avatar`

**السبب:** الـ axios instance في `frontend/src/lib/api.ts` كان مُعرّف بـ
`headers: { 'Content-Type': 'application/json' }`، فكل ريكوست فيه `FormData`
كان بيتبعت بنوع JSON من غير الـ multipart boundary، و ASP.NET بيرفضه بـ 415
قبل ما يوصل للـ action اللي بيعمل bind لـ `IFormFile`.

**الحل:**
- شيلنا الـ Content-Type الافتراضي من `axios.create` (axios بيحط JSON لوحده
  لما الـ body يكون object عادي).
- ضفنا في الـ request interceptor حذف الهيدر لو الـ body كان `FormData`.

الملف: `frontend/src/lib/api.ts`

## 2. شحن المحفظة كان بيرجّع 400 (Bad Request)
`POST /api/v1/wallet/top-up`

**السبب:** الـ action مزيّن بـ `[Idempotent]`، و`IdempotentAttribute` بيرفض أي
ريكوست من غير هيدر `Idempotency-Key` ويرجّع 400 قبل تنفيذ الـ handler.
الهوك `useInitiateTopUp` مكانش بيبعت الهيدر. نفس المشكلة كانت موجودة (وغير
مكتشفة) في `useRequestWithdrawal` لأن `POST /wallet/withdraw` كمان `[Idempotent]`.

**الحل:** الهوكان بقوا يستقبلوا `idempotencyKey` ويبعتوه عبر `idempotencyHeaders()`،
و`WalletPage` بيولّد المفتاح بـ `useIdempotencyKey` (مفتاح ثابت طول ما القيمة/
الوجهة ثابتة، عشان الدبل-كليك يبقى نفس العملية، ومفتاح جديد لو المستخدم غيّر
القيمة — لأن نفس المفتاح مع body مختلف بيرجّع 409).

الملفات: `frontend/src/hooks/useWallet.ts`, `frontend/src/pages/WalletPage.tsx`

## 3. تحذير react-query: Query data cannot be undefined (vapid-public-key)

**السبب:** `NotificationsController.GetVapidPublicKey` كان بيرجّع المفتاح في
خانة `message` مش `data` (`Success(message: result)`)، والفرونت بيقرأ
`data.data` → `undefined`. نتيجة كده كمان `enablePushNotifications` مكانش
هيشتغل لأن المفتاح فاضي.

**الحل:** `return Success(result);` في الكنترولر، مع `?? null` في الهوك
كحماية إضافية من قيمة `undefined`.

الملفات: `src/Gam3eya.API/Controllers/NotificationsController.cs`,
`frontend/src/hooks/usePushNotifications.ts`

## 4. تحذير: apple-mobile-web-app-capable is deprecated

**الحل:** ضفنا `<meta name="mobile-web-app-capable" content="yes" />` جنب
التاج القديم في `frontend/index.html` (القديم متسيب لدعم إصدارات iOS الأقدم).

---

# تحذيرات البناء (Build Warnings)

## 5. ASPDEPR005 — ForwardedHeadersOptions.KnownNetworks / IPNetwork

`Microsoft.AspNetCore.HttpOverrides.IPNetwork` و`KnownNetworks` اتعملهم
deprecate في ASP.NET Core 9. البديل هو `KnownIPNetworks` مع
`System.Net.IPNetwork`. اتحوّل الكود لـ `System.Net.IPNetwork.TryParse(network, ...)`
بدل تقسيم الـ CIDR يدويًا (وده كمان بيرفض prefix فيه host bits زي 10.1.2.3/8،
واللي كان بيعدي قبل كده).

الملف: `src/Gam3eya.API/Program.cs`

## 6. CS0618 — PageDescriptor.Background(Color)

الميثود اتغيّر اسمها في QuestPDF من إصدار 2022.3 لـ `PageColor`.

الملف: `src/Gam3eya.Infrastructure/Receipts/ReceiptPdfService.cs`

## 7. CS8601 (٦ مواضع) — Possible null reference assignment

الباترن كان:

```csharp
payout.GroupCycle ??= await repo.GetByIdAsync(payout.GroupCycleId, ct) ?? payout.GroupCycle;
```

الـ `?? payout.GroupCycle` في الآخر ما كانش بيعمل أي حاجة: `??=` أصلًا ما بتنفّذش
غير لما القيمة تكون null، يعني الـ fallback نفسه null. والنتيجة إن ممكن تتسند null
لـ navigation property معرّفة non-nullable (`= null!`) — وده بالظبط اللي CS8601
بينبّه عليه. اتحوّلت كل المواضع لـ:

```csharp
if (payout.GroupCycle is null)
{
    var loadedGroupCycle = await repo.GetByIdAsync(payout.GroupCycleId, ct);
    if (loadedGroupCycle is not null)
    {
        payout.GroupCycle = loadedGroupCycle;
    }
}
```

نفس السلوك بالظبط، من غير إسناد null. الملفات:
`CreatePaymentCommandHandler.cs`, `GetPaymentByIdQuery.cs`,
`CancelPayoutCommandHandler.cs`, `PayPayoutCommandHandler.cs`,
`RequestPayoutCommand.cs`, `GetPayoutByIdQuery.cs`.

## 8. IDE0290 — Use primary constructor

ده اقتراح ستايل (Message مش Warning)، وكل الكنترولرز والـ handlers في المشروع
ماشيين على نفس الأسلوب (constructor عادي + readonly fields). تحويل ملف واحد بس
كان هيكسر الاتساق، فاتضاف `.editorconfig` في الروت بيطفّي الاقتراح للسولوشن كله.
لو تفضّل تستخدم primary constructors فعلاً، امسح الملف ده وحوّل الكنترولرز كلها.

---

# مشاكل إضافية

## 9. صور KYC بتترفض بسبب CSP (blob: blocked in img-src)

**الخطأ:**
`Loading the image 'blob:http://localhost:5173/...' violates ... "img-src 'self' data: https:"`

**السبب:** `fetchKycDocumentUrl` في `hooks/useKyc.ts` بيجيب صورة الـ KYC كـ
Blob وبيعمل `URL.createObjectURL(...)` عشان يعرضها في `<img>` — وده بيولّد
رابط بصيغة `blob:...`. الـ CSP المكتوبة في `index.html` بتسمح بـ
`img-src 'self' data: https:` بس، من غير `blob:`، فالمتصفح بيمنع تحميل
الصورة تمامًا.

**الحل:** أضفنا `blob:` لـ `img-src` في الـ meta tag بتاعة CSP:

```
img-src 'self' data: https: blob:;
```

رابط الـ blob ده مايفضلش شغال غير جوه نفس التاب اللي عمله (مش رابط عام
بيوصل لأي حد تاني)، فمفيش مخاطرة إضافية حقيقية من إضافته.

الملف: `frontend/index.html`

## عن خطأ "Cannot read properties of undefined (reading 'startTime')"

الخطأ ده جاي من سكريبت اسمه `VM717` مش من كود المشروع (`et.reportAllChanges`
—ده كود Web Vitals مضغوط بيتحقن غالبًا من إكستنشن في المتصفح زي React
DevTools أو أداة قياس أداء تانية، مش من `react-dom_client.js` ولا أي ملف في
الفرونت اند بتاعنا). جرّب تقفل إضافات الكروم (خصوصًا أي أداة Performance/Web
Vitals) أو تفتح الموقع في نافذة تصفح خفي (Incognito) من غير إضافات، لو
الخطأ اختفى يبقى مؤكد إنه مش من كود المشروع.

---

## 10. تغيير صورة البروفايل مش بيظهر

**السبب:** `LocalAvatarStorageService.SaveAsync` كان بيسمّي ملف الصورة
`{userId}{extension}` بس — يعني لو رفعت صورة جديدة بنفس الامتداد القديم
(jpg بدل jpg مثلًا)، الرابط النهائي (`ProfilePictureUrl`) بيفضل **نفس
الرابط بالظبط**. الملف على السيرفر بيتغيّر فعلاً، لكن بما إن الـ URL
مايتغيرش:
- الـ `<img src="...">` في React مش هيعمل إعادة تحميل (المتصفح بيعتبره
  نفس المصدر).
- حتى لو حصل ريكوست فعلي، المتصفح كتير بيرجع للنسخة اللي في الكاش بتاعه
  لنفس الرابط بدل ما يجيب النسخة الجديدة.

النتيجة: الـ state في الفرونت بيتحدّث صح (`react-query` cache)، بس
الصورة المعروضة فعليًا متتغيرش.

**الحل:** اسم الملف بقى فيه "version stamp" (طابع زمني) بيتغيّر مع كل
رفعة:

```csharp
var fileName = $"{userId}-{DateTime.UtcNow.Ticks}{fileExtension}";
```

وده معناه إن كل رفعة جديدة بتاخد رابط مختلف تمامًا
(`/uploads/avatars/{userId}-638...{ext}`)، فالمتصفح مجبر يجيب النسخة
الجديدة. اتحدّث كمان الكود اللي بيمسح الملفات القديمة عشان يدوّر بنمط
`{userId}-*` (مع بقاء التوافق مع أي ملفات قديمة بالاسم القديم
`{userId}.*` لو موجودة من قبل التحديث ده).

الملف: `src/Gam3eya.Infrastructure/Storage/LocalAvatarStorageService.cs`

---

## 11. خطأ بناء TypeScript: TS2322 في usePushNotifications.ts

```
Type 'Uint8Array<ArrayBufferLike>' is not assignable to type 'string | BufferSource | null | undefined'.
```

**السبب:** ده تعارض في تعريفات الأنواع بين `@types/node` ومكتبة `lib.dom`،
مش خطأ حقيقي وقت التشغيل. لما `@types/node` يكون مُثبّت، النوع العام
`Uint8Array` بيتوسّع ليشمل `SharedArrayBuffer` كخلفية محتملة له
(`Uint8Array<ArrayBufferLike>`)، بينما `BufferSource` (النوع اللي
`PushManager.subscribe()`'s `applicationServerKey` بتطلبه من `lib.dom`)
بيشترط `Uint8Array<ArrayBuffer>` تحديدًا. المصفوفة الفعلية هنا ناتجة من
`atob`/`charCodeAt` وأبدًا مش هتكون `SharedArrayBuffer`، فده مجرد تعارض
تعريفي (نفس المشكلة موثقة في microsoft/TypeScript#60082).

**الحل:** إضافة `as BufferSource` عند تمرير القيمة لـ
`applicationServerKey` — تحويل نوع صريح وآمن، من غير أي تغيير في السلوك
الفعلي وقت التشغيل.

الملف: `frontend/src/hooks/usePushNotifications.ts`

---

# ميزة جديدة: تحديد وسيلة سحب رصيد المحفظة

## الطلب

الأنواع المسموح بيها للمعاملات المالية في النظام هي:
1. **دفع قسط** أو **سحب مستحق** — من خلال المحفظة داخل النظام (موجود بالفعل: `Wallet` في `PaymentMethod`، و`PayInstallmentFromWalletCommand`/`PayPayoutCommandHandler`).
2. **طلبات الدفع كاش** (`CashPaymentRequests`) — موجودة بالفعل كمسار منفصل.
3. **شحن المحفظة عبر بوابة الدفع** (Paymob) — موجود بالفعل (`InitiateWalletTopUp`).
4. **سحب رصيد من المحفظة** عبر: PayPal، فودافون كاش/أورنج كاش/محافظ أخرى، Instapay (رقم هاتف)، Instapay (رابط دفع) — دي كانت ناقصة: حقل "وجهة التحويل" كان نص حر بلا قيود.

التغيير المطلوب فعليًا كان في البند الرابع: تحويل حقل "وجهة التحويل" الحر
لقائمة وسائل سحب محددة (زي الصورة المرفقة)، مع تحقق من شكل البيانات حسب
الوسيلة المختارة.

## التنفيذ

**Backend:**
- `Gam3eya.Domain.Enums.WithdrawalMethod` (جديد): `PayPal`, `MobileWallet`
  (فودافون كاش/أورنج كاش/محافظ أخرى), `InstapayPhone`, `InstapayLink`.
- `WalletWithdrawalRequest.Method` (جديد) - عمود `nvarchar(20)`، نفس أسلوب
  تخزين `Status`.
- `RequestWalletWithdrawalCommand` بقى ياخد `Method` كمان، والتحقق
  (`FluentValidation`) بقى يتأكد إن شكل "وجهة التحويل" مناسب للوسيلة
  المختارة: إيميل لـ PayPal، رقم هاتف مصري لـ MobileWallet/InstapayPhone،
  رابط https لـ InstapayLink.
- `AdminWalletWithdrawalListItem` و`GetPendingWalletWithdrawalsQuery` بقوا
  يرجّعوا `Method` كمان عشان الأدمن يشوف الوسيلة في صفحة المراجعة.
- **Migration جديدة** `AddWalletWithdrawalMethod` (عمود `Method` بقيمة
  افتراضية `MobileWallet` للصفوف القديمة، بما إن الحقل القديم "وجهة
  التحويل" كان بيفترض غالبًا فودافون كاش). لاحظ إني عدّلت الـ Init
  Migration الأصلية زودتها بمايجريشن جديدة فوقها بدل ما اعدل عليها،
  لأنك على الأغلب شغّلت `dotnet ef database update` على الـ Init قبل
  كده. **لازم تشغّل `dotnet ef database update` تاني (أو `dotnet run`
  والتطبيق هيعمل `MigrateAsync()` تلقائيًا عند التشغيل) عشان العمود
  الجديد يتضاف فعليًا لقاعدة البيانات.**

**Frontend:**
- `lib/types.ts`: نوع جديد `WithdrawalMethod`، وأضيف `method` لـ
  `AdminWalletWithdrawalListItem`.
- `hooks/useWallet.ts`: `useRequestWithdrawal` بقى ياخد `method` ويبعته
  مع الطلب.
- `pages/WalletPage.tsx`: نافذة "طلب سحب رصيد" بقت فيها قائمة منسدلة
  "وسيلة السحب" (نفس الخيارات الأربعة بالظبط زي الصورة)، والـ placeholder
  ورسالة الخطأ لحقل "بيانات الاستلام" بيتغيروا حسب الوسيلة المختارة، مع
  تحقق من الشكل قبل الإرسال (نفس قواعد الباك اند).
- `pages/admin/AdminWalletWithdrawalsPage.tsx`: عمود "وسيلة السحب" جديد
  في جدول الطلبات، وبيظهر كمان في نافذة المراجعة قبل "وجهة التحويل".

الملفات:
- `src/Gam3eya.Domain/Enums/WithdrawalMethod.cs` (جديد)
- `src/Gam3eya.Domain/Entities/WalletWithdrawalRequest.cs`
- `src/Gam3eya.Infrastructure/Persistence/Configurations/WalletWithdrawalRequestConfiguration.cs`
- `src/Gam3eya.Infrastructure/Persistence/Migrations/20260917010500_AddWalletWithdrawalMethod.cs` (جديد)
- `src/Gam3eya.Infrastructure/Persistence/Migrations/20260917010500_AddWalletWithdrawalMethod.Designer.cs` (جديد)
- `src/Gam3eya.Infrastructure/Persistence/Migrations/Gam3eyaDbContextModelSnapshot.cs`
- `src/Gam3eya.Application/Features/Wallet/Commands/RequestWalletWithdrawal/RequestWalletWithdrawalCommand.cs`
- `src/Gam3eya.Application/Features/Wallet/Dtos/WalletDtos.cs`
- `src/Gam3eya.Application/Features/Wallet/Queries/GetPendingWalletWithdrawals/GetPendingWalletWithdrawalsQuery.cs`
- `frontend/src/lib/types.ts`
- `frontend/src/hooks/useWallet.ts`
- `frontend/src/pages/WalletPage.tsx`
- `frontend/src/pages/admin/AdminWalletWithdrawalsPage.tsx`

**ملاحظة مهمة:** الـ migration الجديدة كتبتها يدويًا (مفيش `dotnet ef` متاح
في بيئتي)، وراجعتها بعناية (توازن الأقواس، نفس أسلوب Init)، لكن يُفضّل إنك
تتأكد إنها بتتطبّق صح عندك: أول تشغيل بعد التحديث، شوف اللوج إن مفيش خطأ
من `dbContext.Database.MigrateAsync()`، أو شغّل `dotnet ef database
update` يدويًا من مجلد `src/Gam3eya.API`.

---

# System.InvalidOperationException عند شحن المحفظة (فشل Paymob Intention)

**الحالة:** الرسالة العربية العامة دي متعمّدة (`PaymobPaymentGatewayService.CreateIntentionAsync`)
عشان محدش يشوف رسالة خطأ خام من Paymob على الشاشة. السبب الحقيقي كان
بيتسجّل بس في الـ Logger (`_logger.LogError("Paymob intention creation
failed with status {StatusCode}: {Body}", ...)`) - مش موجود في الـ
Exception نفسها، فمكانش ظاهر في نافذة الـ Exception بتاعة Visual Studio
زي اللي وريتني إياها.

**الحل:** ضفت الرد الحقيقي من Paymob (status code + body) كـ
`InnerException` جوه نفس الـ `InvalidOperationException`. الرسالة اللي
بتوصل للمستخدم في الواجهة متغيرتش (لسه عربي عام)، لكن دلوقتي تقدر تشوف
السبب الحقيقي فورًا من نافذة الـ Exception في Visual Studio
(InnerException) أو من `ex.InnerException.Message`.

الملف: `src/Gam3eya.Infrastructure/PaymentGateway/PaymobPaymentGatewayService.cs`

## إزاي تلاقي السبب الحقيقي دلوقتي

1. جرّب تعمل الشحن تاني وشوف تفاصيل الـ Exception في Visual Studio -
   افتح "InnerException" في الـ debugger أو في نافذة الخطأ، أو ابعتلي
   نص `Paymob {StatusCode} ...: {Body}`.
2. أو من غير حتى إعادة المحاولة: دور في الـ Console/Output بتاع التطبيق
   وقت الطلب على سطر بالظبط بيبدأ بـ
   `Paymob intention creation failed with status ...` - ده موجود بالفعل
   (`LogLevel:Default` = Information، فالـ LogError هيظهر عادي).

## احتمالات شائعة جدًا لنفس هذا الخطأ بالظبط مع الإعدادات الحالية

لاحظت إن `appsettings.json` فيه مفاتيح Paymob حقيقية (test keys) مكتوبة
مباشرة في الملف، رغم إن `SECRETS.md` بتاع المشروع نفسه بيقول صراحة إن
`SecretKey`/`PublicKey`/`HmacSecret` لازم تيجي من User Secrets مش من
appsettings.json (لأن الملف ده متتبّع في git). الاحتمالات الأقرب:

1. **مفتاح Sandbox قديم/ملغي**: `Paymob:SecretKey` الحالي
   (`egy_sk_test_...`) يمكن يكون كان صالح وقت ما اتحط في الملف، لكن
   دلوقتي متجدد أو الحساب التجريبي بتاعه بقى غير نشط. Paymob بيرجع
   401/400 في الحالة دي.
2. **IntegrationId (5769181) مش تابع لنفس حساب SecretKey**، أو مش
   integration نوعه "Online Card/Wallet" مفعّل لـ Unified Intention API.
3. **الحساب لسه محتاج تفعيل/KYB** على لوحة تحكم Paymob حتى لو في وضع
   Sandbox.

**التوصية:** روح على [Paymob Dashboard](https://accept.paymob.com) >
Developers > Payment Integrations، وتأكد إن الـ Secret Key والـ
Integration ID شغالين ومرتبطين ببعض، وجرّب تولّد Secret Key جديد لو
الأول مش شغال، وحطّه عن طريق `dotnet user-secrets set "Paymob:SecretKey"
"..."` بدل appsettings.json (وأزل القيمة الحالية من appsettings.json
نهائيًا واعتبرها متسربة - غيّرها في لوحة Paymob بغض النظر إنها test key).

---

## السبب الحقيقي لخطأ Paymob: اسم حقل غلط في الطلب

بفضل الـ InnerException اللي بقى ظاهر، السبب طلع:

```
Paymob 400 BadRequest: {"amount":["This field is required."]}
```

**السبب:** الكود كان بيبعت قيمة المبلغ في حقل اسمه `amount_cents`
(الاسم القديم في Paymob's Auth Token API القديمة)، لكن Paymob's Unified
Intention API (`POST /v1/intention/`) - اللي المشروع فعليًا بيستخدمها -
بتتوقع اسم الحقل يكون `amount` بالظبط (القيمة نفسها لسه بالقرش/سنت، بس
الاسم مختلف). يعني Paymob كانت بترفض الطلب كله لأن الحقل المطلوب أصلًا
(`amount`) مكانش موجود، رغم إن القيمة كانت متبعتة تحت اسم تاني.

**الخطورة:** الباج ده كان مؤثر على **كل** طرق الدفع اللي بتعدي على
Paymob في المشروع كله، مش بس شحن المحفظة:
- `InitiateWalletTopUpCommand` (شحن المحفظة)
- `InitiateGatewayPaymentCommand` (دفع قسط أونلاين)
- `InitiateSubscriptionPaymentCommand` (دفع اشتراك الخطة)

كلهم بيمروا على نفس `PaymobPaymentGatewayService.CreateIntentionAsync`،
يعني كانوا كلهم بيفشلوا بنفس الطريقة بالظبط.

**الحل:** غيّرت اسم الخاصية في `PaymobIntentionRequest` من `AmountCents`
لـ `Amount` (فالتحويل التلقائي لـ snake_case بقى بيطلع `amount` بدل
`amount_cents`)، من غير أي تغيير في القيمة نفسها أو باقي الحقول.

الملف: `src/Gam3eya.Infrastructure/PaymentGateway/PaymobPaymentGatewayService.cs`

جرّب الشحن تاني بعد التحديث ده - المفروض يشتغل دلوقتي.

---

# ميزة: تقييد وسائل الدفع/الصرف حسب المطلوب

## 1) دفع القسط: كاش (طلب دفع) أو من رصيد المحفظة فقط

شيلت خيار "دفع إلكتروني" (بطاقة عبر Paymob) بالكامل من نافذة دفع القسط
الذاتي (self-service). دلوقتي العضو عنده خياران بس:
- **المحفظة**: خصم فوري من رصيد محفظته (لو الرصيد كافي).
- **دفع كاش**: بيبعت طلب `CashPaymentRequest` بينتظر تأكيد محصّل/مدير.

**من حب يدفع بالبطاقة أو محفظة إلكترونية**، الطريق بقى: يشحن محفظته
الأول من `WalletPage` (بوابة الدفع)، وبعدين يدفع القسط من المحفظة.

اتعمل الحجب على مستويين:
- **الفرونت**: `PayInstallmentModal.tsx` - شيل زرار "دفع إلكتروني" والكود
  المرتبط بيه بالكامل.
- **الباك اند (دفاع في العمق)**: `InitiateGatewayPaymentCommand` بقى
  يرفض أي طلب مباشر (حتى لو حد نده الـ API مباشرة من غير الواجهة) برسالة
  واضحة، بدل ما ينفّذ الدفع عبر البوابة. الكود القديم اتسيب في الـ git
  history لو احتجتوا ترجعوه يومًا.

الملفات:
- `frontend/src/components/payments/PayInstallmentModal.tsx`
- `src/Gam3eya.Application/Features/Payments/Commands/InitiateGatewayPayment/InitiateGatewayPaymentCommand.cs`

## 2) صرف المستحق (Payout): يروح لرصيد المحفظة مباشرة

قبل كده كان فيه طريقتان لصرف المستحق:
- **مدير يصرفه يدويًا** (`PayPayoutCommand`) - كان بياخد "طريقة الصرف"
  (كاش/فودافون كاش/بطاقة/إلخ) ورقم مرجعي، على أساس إنه حوّل الفلوس
  بره النظام.
- **المستفيد يطلبه بنفسه** (`RequestPayoutCommand`) - وده كان بيعمل
  **تحويل فودافون كاش حقيقي عبر Paymob Payouts API** لحظة التأكيد!

**دلوقتي الاتنين بيعملوا نفس الحاجة بالظبط**: إضافة المبلغ فورًا لرصيد
محفظة المستفيد داخل النظام - من غير أي تحويل خارجي، ومن غير أي اختيار
لطريقة الصرف. المستفيد بعد كده يقدر يسحب من محفظته لـ PayPal/فودافون
كاش/أورنج كاش/Instapay من صفحة المحفظة (الميزة اللي عملناها قبل كده).

- إضافة نوع جديد `WalletTransactionType.PayoutCredit` (تخزين نصّي، من
  غير أي migration مطلوبة).
- منطق التسوية المشترك اتحط في مكان واحد
  (`PayoutWalletCredit.SettleAsync`) يستخدمه الاتنين، عشان الطريقتين
  ميختلفوش أبدًا في معنى "تم الصرف".
- `RequestPayoutCommand` بقى مايطلبش رقم محفظة فودافون كاش خالص (اتشال
  الحقل بالكامل) - المستفيد بس بيأكد الاستلام.
- `PayPayoutCommand` بقى مايطلبش "طريقة الصرف" ولا "رقم مرجعي" - بس
  تاريخ الصرف وملاحظات اختيارية.
- الواجهة: `RequestVodafoneCashPayoutModal.tsx` بقت مجرد تأكيد بسيط
  (مفيش فورم)، و`PayPayoutModal.tsx` شالت اختيار طريقة الصرف.

**ملاحظة مهمة:** الـ endpoint اللي بيعمل تحويل فودافون كاش حقيقي عبر
Paymob (`IPayoutGatewayService`/`PaymobPayoutGatewayService`) اتسيب في
الكود (مش متستخدم دلوقتي) لو حبيتوا ترجعوا تفعّلوه مستقبلًا كخيار إضافي،
لكنه مش بيتنادى من أي مكان حاليًا.

الملفات:
- `src/Gam3eya.Domain/Enums/WalletTransactionType.cs`
- `src/Gam3eya.Application/Features/Payouts/Common/PayoutWalletCredit.cs` (جديد)
- `src/Gam3eya.Application/Features/Payouts/Commands/PayPayout/PayPayoutCommandHandler.cs`
- `src/Gam3eya.Application/Features/Payouts/Commands/RequestPayout/RequestPayoutCommand.cs`
- `src/Gam3eya.Application/Features/Payouts/Dtos/PayoutResponse.cs`
- `src/Gam3eya.API/Controllers/PayoutsController.cs`
- `frontend/src/lib/types.ts`
- `frontend/src/hooks/usePayouts.ts`
- `frontend/src/pages/groups/PayPayoutModal.tsx`
- `frontend/src/pages/groups/RequestVodafoneCashPayoutModal.tsx`
- `frontend/src/pages/groups/tabs/PayoutsTab.tsx`
- `frontend/src/pages/WalletPage.tsx` (إضافة تسمية معاملة "صرف مستحق")

**لا حاجة لـ migration جديدة في هذه الدفعة** - كل التغييرات إما منطق
تطبيق (Application layer) أو قيمة enum جديدة مخزّنة كنص، مفيش عمود جديد
في قاعدة البيانات.

## 3) شحن المحفظة (بوابة الدفع) وسحبها (PayPal/محافظ/Instapay)

من غير تغيير - دي أصلًا شغالة من الدفعات السابقة.

---

# حل جذري: شحن المحفظة يفضل يبان 0 حتى لو الدفع نجح فعلاً

## التشخيص الكامل

في المحادثة اللي فاتت اكتشفنا إن الرابط اللي بتوصله (`https://gam3eya.runasp.net/wallet?...`)
هو مجرد **تحويل من المتصفح (redirection)** بعد نجاح الدفع عند Paymob -
صفحة `WalletPage` مش بتعمل أي حاجة بالـ query params دي، وبتعرض بس
الرصيد المخزّن فعليًا في قاعدة البيانات. **الشحن الفعلي بيحصل في مكان
تاني تمامًا**: webhook منفصل (server-to-server) بترسله Paymob لـ
`https://gam3eya-api.runasp.net/api/v1/payments/gateway/paymob/webhook`
بشكل غير متزامن (async) ومستقل تمامًا عن تحويل المتصفح.

المشكلة: لو الـ webhook ده - لأي سبب (سيرفر استضافة مجاني بطيء/نايم،
جدار حماية، إلخ) - ما وصلش أو اتقفل بأي شكل، **الرصيد يفضل صفر للأبد**
حتى لو الدفع نجح فعلاً عند Paymob وظهرت صفحة "نجاح" للمستخدم. الصفحة
القديمة ماكانتش عندها أي آلية احتياطية غير انتظار الـ webhook.

## الحل: التحقق من نفس رابط التحويل (Redirect) كمصدر ثقة بديل

Paymob بتوقّع رابط التحويل نفسه (Redirect) بنفس الـ HMAC secret اللي
بتوقّع بيه الـ webhook - ده موثّق رسميًا عندهم تحت اسم "Transaction
Response Callback"، ومصمّم عشان يُستخدم بالظبط في الحالة دي: تأكيد
الدفع مباشرة من رابط التحويل نفسه، من غير أي اعتماد على وصول الـ
webhook أصلاً. بما إن محدش غير Paymob عنده الـ secret ده، فالتوقيع لو
صح يبقى موثوق **بنفس درجة الـ webhook بالظبط** - مش "الوثوق في مدخلات
المستخدم".

### التنفيذ

1. **`PaymobRedirectMapper`** (جديد) - بيحوّل الـ query string المسطّح
   بتاع رابط التحويل (`order=612471328`, `source_data.pan=1111`, إلخ)
   لنفس شكل الـ JSON المتداخل اللي الـ webhook بيستقبله
   (`{"order":{"id":612471328,...}}`, `{"source_data":{"pan":"1111",...}}`) -
   نفس الأسماء والترتيب اللي Paymob موثّقاه لحساب الـ HMAC.

2. **Endpoint جديد** `POST /api/v1/payments/gateway/paymob/confirm-redirect`
   ([AllowAnonymous], زي الـ webhook بالظبط) - بياخد الـ query string
   كامل، يحوّله لنفس شكل الـ JSON، ويبعته لنفس `HandlePaymobWebhookCommand`
   اللي الـ webhook الحقيقي بيستخدمه. **نفس كود التحصيل بالظبط**، مفيش
   منطق تجاري مكرر يمكن يختلف مع الوقت عن الـ webhook.

3. **الفرونت (`WalletPage.tsx`)**: أول ما الصفحة تفتح ولاقت في الرابط
   `hmac` و `merchant_order_id` (يعني إحنا لسه راجعين من Paymob)، بتنده
   على الـ endpoint الجديد فورًا، وبعد الرد (نجح أو فشل) بتـ:
   - تحدّث رصيد المحفظة المعروض (`invalidateQueries`).
   - تشيل الـ query string من الرابط (`navigate('/wallet', {replace:true})`)
     عشان لو المستخدم عمل refresh الصفحة ما تعيدش المحاولة (مش ضارة لأنها
     idempotent، بس مالهاش داعي).

النتيجة: الرصيد بيتحدث **فورًا لحظة رجوع المستخدم من صفحة الدفع**، من
غير ما ننتظر الـ webhook خالص. لو الـ webhook وصل بعد كده كمان (طبيعي
وسليم)، هيلاقي العملية خلصت بالفعل ومش هيعمل حاجة تانية (idempotent).

**ملحوظة:** ده بيحل المشكلة بغض النظر تمامًا عن سبب تأخر/فشل الـ
webhook (استضافة بطيئة، HMAC غلط كان متسجل قبل كده، إلخ) - وبرضه
بيفضل مفيد كطبقة حماية إضافية حتى لو اتصلح سبب الـ webhook نفسه لاحقًا.

الملفات:
- `src/Gam3eya.Application/Features/Payments/Common/PaymobRedirectMapper.cs` (جديد)
- `src/Gam3eya.API/Controllers/PaymentsController.cs` (endpoint جديد `confirm-redirect`)
- `frontend/src/pages/WalletPage.tsx` (استدعاء الـ endpoint عند الرجوع من الدفع)

**مهم:** ده بيحل مشكلة شحن المحفظة تحديدًا (اللي طلبتها). نفس الفكرة
ممكن تتطبّق على صفحة نتيجة دفع القسط (`GatewayPaymentResultPage.tsx`)
واشتراك الباقات لو حبيت نفس الحماية هناك - قولّي لو عايز أعملها.

---

## نفس الحل اتطبّق على صفحة نتيجة اشتراك الباقات ودفع القسط أونلاين

بما إن الـ endpoint اللي عملناه (`/payments/gateway/paymob/confirm-redirect`)
عام وبيمرّ على نفس `HandlePaymobWebhookCommand` اللي بيتعامل مع
شحن المحفظة **ودفع القسط عبر البوابة والاشتراكات** كلهم مع بعض، كان
هيبقى غير منطقي إننا نصلّح المحفظة بس ونسيب صفحتين تانيين عندهم نفس
الثغرة بالظبط:

- **`SubscriptionCheckoutResultPage.tsx`** - صفحة نتيجة دفع اشتراك
  الباقة (`/subscriptions/checkout/result`) - كانت بتعتمد بالكامل على
  وصول الـ webhook، ولو اتأخر أو فشل كانت هتفضل عالقة على "جاري تأكيد
  الاشتراك" للأبد.
- **`GatewayPaymentResultPage.tsx`** - صفحة نتيجة دفع القسط أونلاين
  (`/payments/gateway/result`) - نفس المشكلة بالظبط. **ملحوظة:** الصفحة
  دي بقت فعليًا مش بتُستخدم حاليًا بعد ما قفلنا خيار "دفع إلكتروني" للقسط
  الذاتي في تحديث سابق، لكن سيبتها شغالة (مش هتتضر) لو رجعتوا تفعّلوا
  الخيار ده يومًا، أو لو فيه مسار تاني بينده عليها.

الاتنين دلوقتي بيعملوا بالظبط زي `WalletPage.tsx`: أول ما الصفحة تفتح
ولاقت `hmac` و `merchant_order_id` في الرابط، بتنده على
`confirm-redirect` فورًا، والـ polling الموجود أصلًا في الصفحتين
(بيعيد السؤال كل 2.5 ثانية لحد ما يخلص) هيلتقط النتيجة خلال ثواني بدل
ما يستنى الـ webhook.

الملفات:
- `frontend/src/pages/subscriptions/SubscriptionCheckoutResultPage.tsx`
- `frontend/src/pages/payments/GatewayPaymentResultPage.tsx`

**بكده الحل موحّد على كل نقاط الدفع الثلاث (محفظة/قسط/اشتراك) - نفس
الـ endpoint، نفس المنطق، صفر تكرار للكود.**

---

# 409 Conflict عند confirm-redirect (بعد تصحيح الـ HMAC)

## الخبر الكويس الأول

بعد ما صحّحت الـ HMAC Secret، **الـ webhook الحقيقي بقى بيوصل وينجح فعلاً** -
وده بالظبط اللي سبب الـ 409 الجديد ده، مش علامة على عطل.

## السبب

- الـ webhook الحقيقي من Paymob.
- الـ fallback (`confirm-redirect`) اللي بنيناه على نفس المتصفح.

الاتنين وصلوا في نفس اللحظة تقريبًا، وقروا حالة العملية "Pending" **قبل**
ما أي حد منهم يحفظ في قاعدة البيانات، فالاتنين كملوا التنفيذ. لما حاولوا
يحفظوا، الطلب اللي وصل السيرفر بعد التاني لقى إن الصف (Wallet/WalletTopUpTransaction/
إلخ) اتغيّر بالفعل (كل الجداول دي عندها `RowVersion` لمنع التعارض)، فرمى
EF Core استثناء `DbUpdateConcurrencyException`، واللي بيتحوّل لـ 409 في
`ExceptionHandlingMiddleware`.

**العملية الأولى اللي كسبت السباق شحنت المحفظة/فعّلت الاشتراك صح فعلاً** -
الـ 409 ده مجرد فشل غير ضار للمحاولة الزائدة المتأخرة بجزء من الثانية.

## الحل

`HandlePaymobWebhookCommandHandler` بقى يمسك `DbUpdateConcurrencyException`
ويتعامل معاه بنفس منطق "already processed" الموجود أصلًا للحالة العادية
(لما الحالة تكون خلصت قبل القراءة) - بس هنا بيمسك نفس الحالة لما تحصل
بعد القراءة مباشرة (سباق حقيقي)، بدل ما يسيبها تطلع كـ 409 ظاهر للمتصفح.

النتيجة: أي سباق زي ده دلوقتي بيترجم لـ 200 هادئة بدل 409، من غير أي
تأثير على صحة العملية - اللي كسب السباق هو اللي بيفضل مسؤول عن التنفيذ
الفعلي زي ما هو دايمًا.

الملف: `src/Gam3eya.Application/Features/Payments/Commands/HandlePaymobWebhook/HandlePaymobWebhookCommand.cs`

**تأكد من رصيد محفظتك دلوقتي - يُفترض إنه اتشحن صح من أول مرة رغم الـ 409
اللي ظهر في الـ console.**

---

# حل جذري: الدفع ينجح في Paymob لكن رصيد المحفظة ما بيزيدش

## السبب الحقيقي
`WalletLedger.ApplyAsync` كان بيعمل `Repository<Wallet>().Update(wallet)` على المحفظة اللي لسه
مضافة (`Added`) في `GetOrCreateAsync`. الـ `Update()` بيحوّل الـ Added لـ Modified، فـ EF
بيبعت `UPDATE` لصف مش موجود أصلًا → 0 صفوف → `DbUpdateConcurrencyException`.
وده المكان **الوحيد** اللي بيتعمل فيه Wallet في المشروع، يعني أول شحن (وأي أول عملية على المحفظة)
كان بيفشل دايمًا، والمحفظة عمرها ما كانت بتتكوّن.

الفشل ده كان بيظهر كـ 409 في `confirm-redirect`، والإصلاح السابق (`catch DbUpdateConcurrencyException`
في `HandlePaymobWebhookCommand`) كان بيبلعه ويرجّع 200 مع سطر لوج بيقول
"lost a race with a concurrent delivery" - فالـ webhook كان "ينجح" من غير أي إضافة رصيد.
**للتأكد من اللوج على السيرفر:** دوّر على السطر ده بالظبط في `logs/gam3eya-*.log`.

## اللي اتغيّر
- `WalletLedger.cs`: شلنا `Update(wallet)` (الـ tracking بيلتقط تغيير `Balance` لوحده) وحطينا `Id` للـ ledger entry من البداية.
- `HandlePaymobWebhookCommand.cs`: تحديد نوع العملية بالـ `merchant_order_id` عبر الجداول التلاتة
  (مافيش fallthrough)، شحن المحفظة كله (Credit + Completed + ProviderTransactionId + WalletTransactionId)
  في `SaveChangesAsync` واحد، تحقق من المبلغ/العملة، منع استخدام نفس عملية Paymob لشحنتين،
  قبول success متأخر بعد Failed، وتجاهل refund/void. والـ catch بقى بيتأكد من الداتابيز إن
  الطلب التاني فعلًا خلّص العملية قبل ما يعتبرها duplicate، وإلا بيرمي الخطأ (Paymob هيعيد المحاولة).
- `PaymobRedirectMapper.cs`: بيقبل `order`/`order_id` و`source_data.*`/`source_data_*` و`special_reference`.
- `PaymobPaymentGatewayService.cs`: لوجات `[Paymob] Intention created` وتشخيص فشل الـ HMAC (أسماء الحقول الفاضية بس) وتحذير لو `NotificationUrl` غلط.
- `InitiateWalletTopUpCommand.cs`: لوج `[WalletTopUp] Created`.
- جديد: `GET /api/v1/wallet/top-up/{id}` و`GET /api/v1/wallet/top-up/by-order/{merchantOrderId}` (صاحب الشحنة بس، غيره 404).
- `WalletPage.tsx` / `useWallet.ts` / `types.ts`: بعد الرجوع من Paymob الصفحة بتسأل الباك اند عن حالة الشحنة
  (polling كل 2.5 ثانية لحد 90 ثانية) وبتعرض "جاري التحقق"، وبعدين بتعمل refetch للرصيد من `GET /wallet`.
  مفيش أي تعديل للرصيد من الفرونت.
- Migration جديدة `20260919120000_AddWalletTopUpIdempotencyIndexes`: فهرسين unique (SQL خام، من غير تغيير في الـ Model/Snapshot).

**لازم:** شغّل المشروع محليًا الأول وراقب `MigrateAsync()` قبل النشر.

---

# صفحة المحفظة: الإجمالي / المتاح / المحجوز

السحب بيخصم من المحفظة لحظة الطلب (`RequestWalletWithdrawalCommand`) ويرجّع المبلغ لو الأدمن رفض، فبقى:

- **المتاح** (`balance`) = رصيد المحفظة (نفس المعنى القديم، فـ `PayInstallmentModal` ما اتأثرش).
- **المحجوز** (`reservedBalance`) = مجموع طلبات السحب `Pending` بتاعة المستخدم.
- **الإجمالي** (`totalBalance`) = المتاح + المحجوز.
- إحصائيات كلية: إجمالي الشحن، المستحقات المستلمة، الأقساط المدفوعة من المحفظة، إجمالي المسحوب (Completed بس).

الملفات: `WalletDtos.cs`، `GetMyWalletQuery.cs`، `GetMyWalletWithdrawalsQuery.cs` (جديد)، `WalletController.cs`
(`GET /api/v1/wallet/withdrawals`)، وفي الفرونت `WalletPage.tsx` و`components/wallet/*` (جديد) و`useWallet.ts` و`types.ts`.
مفيش migration ولا تغيير في الداتابيز.

---

# Paymob 404 "Integration ID/Name does not exist" + مراجعة مسار شحن المحفظة

**المسار اللي بيرمي الخطأ:** `InitiateWalletTopUpCommand` (سطر `CreateIntentionAsync`) -> `PaymobPaymentGatewayService`.
ده مسار الـ hosted checkout (Intention API: `POST /v1/intention/` بـ `payment_methods=[integrationId]`).
شاشتَي المحفظة وفوري الـ in-app بيرجعوا قبل السطر ده، فالـ 404 جاي من واحد من التلاتة:
Card = `5769181` / Mobile Wallet (لما `Paymob:ApiKey` فاضي) = `5814467` / Fawry (Kiosk) = `5934733`.
الرقم `5814469` (Cash Collection) **مش موجود في أي ملف** ومش بيتبعت لـ Paymob أبدًا.

**اللي اتغيّر**
- `PaymobPaymentGatewayService`: كل فشل دلوقتي بيتسجّل بـ PaymentMethod / IntegrationId / Amount / Currency / MerchantOrderId /
  HTTP status / Endpoint / رد Paymob (مقصوص) + وضع الـ SecretKey (test/live) وبصمة قصيرة منه (مش المفتاح نفسه).
  الـ Timeout وانقطاع الشبكة بقوا بيتحولوا لنفس رسالة الفشل الآمنة بدل ما يطلعوا 500. الـ IntegrationId
  بقى ظاهر في `InnerException`. الرسالة العربية للمستخدم متغيّرتش.
- `PaymobConfigurationDiagnostics` (جديد) + سطر في `Program.cs`: عند الإقلاع بيتسجّل ملخص الإعدادات الفعّالة
  وأي مشكلة تتثبت من الإعدادات لوحدها (PublicKey شكله مش pk، اختلاف test/live، تكرار Integration ID بين وسيلتين...).
- `WalletTopUpMethods.ResolveIntegrationId` بقى هو المصدر الوحيد للـ mapping: `StartMobileWalletPaymentCommand` و
  `CreateFawryReferenceCommand` كانوا بيقروا الـ IDs مباشرة من الـ options (مصدر تاني).
- `HandlePaymobWebhookCommand`: مسارات الاشتراك والأقساط ماكانش فيها أي فحص لمبلغ/عملة الـ callback، ومفيش حاجة بتمنع
  استخدام نفس Paymob transaction لتسوية أكتر من عملية (الـ unique index بيغطي جدول شحن المحفظة بس). دلوقتي: الفحصين
  موجودين في التلاتة. (الـ `merchant_order_id` مش ضمن الحقول المتوقّعة في الـ HMAC، فالـ HMAC لوحده مايكفيش يربط الدفعة بعملية بعينها.)
- `.env.example`: أضفت `WalletIntegrationId` / `KioskIntegrationId` / `InstapayIntegrationId` / `ApiKey` (من غيرهم نشر Docker كان بيخبّي الوسايل دي).

**لسه محتاج تحقق يدوي** (مايتثبتش من الكود):
1. شغّل الـ API وشوف سطر `[Paymob] Effective configuration` في الـ log - قارن `SecretKeyFingerprint` ببصمة المفتاح اللي في الداشبورد
   (`echo -n <المفتاح> | sha256sum | cut -c1-8`)، واتأكد إن الـ IDs الفعّالة هي نفس الأرقام في Developers > Payment Integrations.
2. `dotnet user-secrets list` (من `src/Gam3eya.API`) وشوف لو فيه `Paymob:*` بيغطي قيم appsettings.json.
3. `Paymob:PublicKey` لازم تكون `egy_pk_test_...` مش الـ API Key الطويل. الـ API Key مكانه `Paymob:ApiKey`.
4. اتأكد إن نوع الـ integration رقم 5934733 هو Kiosk (فوري) فعلًا - الكود مسمّيه كده لكن الداشبورد اللي اتقدّم ما بيقولش نوعه.
