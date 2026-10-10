# DEPLOYMENT.md — الجاهزية للنشر على runasp.net

هذا الملف يغطي المرحلة 8 من التقوية: خطوات الترحيل/النشر، خطة التراجع، قائمة تحويل
Paymob للوضع الحي، والنسخ الاحتياطي. راجع أيضًا **README.md** (الإعداد المحلي)
و**SECRETS.md** (كل قيمة سر وطريقة ضبطها) و**AUDIT.md**/**FINAL_REPORT.md**
(الفحص الكامل).

---

## 1. استراتيجية الترحيل (Migrations) - لا auto-migrate أعمى في الإنتاج

`Program.cs` حاليًا يشغّل `dbContext.Database.MigrateAsync()` تلقائيًا عند الإقلاع
**فقط في Development/Testing**. في Production، لازم تُطبَّق الـ migrations **كخطوة
منفصلة** قبل تشغيل النسخة الجديدة من الكود:

### الخطوات (قبل كل نشر فيه migration جديدة)

1. **ولّد سكريبت SQL** بدل تطبيق مباشر، عشان تقدر تراجعه قبل التنفيذ:
   ```bash
   dotnet ef migrations script <آخر-migration-مطبّقة-فعليًا> --project src/Gam3eya.Infrastructure --startup-project src/Gam3eya.API --output migration.sql --idempotent
   ```
   الخيار `--idempotent` يخلي السكريبت آمن للتنفيذ حتى لو بعض الـ migrations مطبّقة
   بالفعل (بيتحقق من جدول `__EFMigrationsHistory` بنفسه).

2. **راجع السكريبت يدويًا** قبل التنفيذ - خصوصًا أي `DROP COLUMN`/`ALTER COLUMN` قد
   يفقد بيانات، وأي `CREATE UNIQUE INDEX` قد يفشل لو فيه بيانات مكررة حاليًا (راجع
   القسم 1.1 تحت).

3. **خذ نسخة احتياطية من قاعدة البيانات** (راجع القسم 4) قبل التنفيذ.

4. **نفّذ السكريبت** على قاعدة بيانات الإنتاج مباشرة (عبر أداة إدارة SQL Server
   المتاحة من لوحة تحكم runasp.net، أو `sqlcmd`).

5. **انشر كود الـ API الجديد** بعد نجاح تطبيق السكريبت، مش قبله (الكود الجديد يتوقع
   العمود/الـ index الجديد موجود).

### 1.1 Migrations جديدة لازم تتولّد قبل النشر (من هذه الجلسة)

الجلسة دي عدّلت entities/configurations بتحتاج migration جديدة، لكن ملفات الـ
migration نفسها **لم تُنشأ** (بيئة الفحص هنا بلا `dotnet`/`dotnet-ef` - راجع
AUDIT.md). لازم تولّدها إنت محليًا بعد مراجعة الكود:

```bash
# 1) RowVersion على WalletWithdrawalRequest (منع استرداد سحب مرفوض مرتين)
dotnet ef migrations add AddRowVersionToWalletWithdrawalRequest \
  --project src/Gam3eya.Infrastructure --startup-project src/Gam3eya.API

# 2) Unique filtered index على ProviderTransactionId في 4 جداول
# ⚠️ قبل التوليد/التطبيق، شغّل على كل جدول من الأربعة (لو فيه بيانات فعلية بالفعل):
#   SELECT ProviderTransactionId, COUNT(*) FROM PaymentGatewayTransactions
#   WHERE ProviderTransactionId IS NOT NULL GROUP BY ProviderTransactionId HAVING COUNT(*) > 1;
# (كرّر لـ PayoutGatewayTransactions، SubscriptionPaymentTransactions، WalletTopUpTransactions)
# لو رجع أي صف، لازم تحل التكرار يدويًا الأول (Paymob transaction id متكرر فعليًا
# يعني على الأغلب سجل خاطئ يستحق تحقيق، مش بيانات شرعية) - المigration هتفشل عند
# التطبيق لو فيه تكرار غير محلول.
dotnet ef migrations add AddProviderTransactionIdUniqueIndexes \
  --project src/Gam3eya.Infrastructure --startup-project src/Gam3eya.API

# 3) Index على Users.PhoneNumber (تسجيل الدخول برقم الموبايل)
# لا تحتاج فحص تكرار مسبق - ده index عادي مش unique (رقم الهاتف مش فريد حاليًا،
# راجع قسم "محتاج مدخلات مني" في FINAL_REPORT.md).
dotnet ef migrations add AddPhoneNumberIndexToUsers \
  --project src/Gam3eya.Infrastructure --startup-project src/Gam3eya.API

# 4) ميزة الدعم الفني: جدولين جديدين بالكامل (SupportTickets، SupportTicketMessages)
# جدول جديد بالكامل، بدون بيانات قديمة - لا تحتاج فحص تكرار.
dotnet ef migrations add AddSupportTickets \
  --project src/Gam3eya.Infrastructure --startup-project src/Gam3eya.API
```

بعد التوليد، راجع ملفات الـ migration الناتجة يدويًا (تأكد إنها بس بتضيف
العمود/الـ index المتوقع، بدون أي `DROP`/تغيير غير متوقع)، وابنِ واختبر المشروع
(`dotnet build && dotnet test tests/Gam3eya.PaymobTests && dotnet test
tests/Gam3eya.IntegrationTests`) قبل تطبيقها.

---

## 2. خطوات النشر على runasp.net

1. تأكد إن `appsettings.Production.json` (منسوخ من `appsettings.Production.example.json`
   ومملوء بقيم حقيقية) موجود على السيرفر، **أو** كل القيم مضبوطة كمتغيرات بيئة من
   لوحة تحكم runasp.net (Web.config `<appSettings>` أو IIS Application Settings -
   راجع SECRETS.md لتفاصيل كل قيمة).
2. تأكد إن `Storage:AvatarsRootPath` و`Storage:DataProtectionKeysPath` بيشيروا لمجلد
   **خارج** مجلد النشر نفسه (راجع SECRETS.md) - وإلا هتتمسح مع كل نشر.
3. طبّق أي migration جديدة (القسم 1) **قبل** رفع الكود الجديد.
4. ارفع ملفات النشر (`dotnet publish -c Release`) لمجلد التطبيق على runasp.net (FTP
   أو Web Deploy حسب إعداد الحساب).
5. بعد إعادة التشغيل، تحقق من:
   - `GET /health/live` يرجع 200.
   - `GET /health/ready` يرجع 200 (يعني الاتصال بقاعدة البيانات شغّال).
   - `GET /health/paymob` (اختياري - فحص وصول شبكي بس، مش نداء API حقيقي).
   - أول سطر لوج بعد الإقلاع (`PaymobConfigurationDiagnostics`) - تأكد مفيش تحذيرات
     integration id = 0.
6. اختبر دورة دفع كاملة على وضع الاختبار (Test mode) قبل التحويل للحي (القسم 3).

---

## 3. قائمة تحويل Paymob للوضع الحي (Live)

لا تحوّل لمفاتيح Live قبل التأكد من كل بند هنا:

- [ ] **مفاتيح Live** جديدة تمامًا من لوحة Paymob (`SecretKey`, `PublicKey`,
      `ApiKey`, `HmacSecret`) - **غير** مفاتيح الاختبار المستخدمة حاليًا. اضبطها عبر
      User Secrets/متغيرات البيئة، **ليس** في أي ملف appsettings مُتتبَّع.
- [ ] **Integration IDs الحية** لكل وسيلة دفع (Card, Wallet, Kiosk, InstaPay لو
      متاحة) - أرقام مختلفة تمامًا عن أرقام الاختبار. اضبط
      `Paymob:IntegrationId`/`WalletIntegrationId`/`KioskIntegrationId`/`InstapayIntegrationId`.
- [ ] **رابط الـ Webhook** (`Paymob:NotificationUrl`) مضبوط في لوحة Paymob نفسها
      (مش بس appsettings) ليشير لنطاق الإنتاج الفعلي:
      `https://<نطاق-الـ-API-الحقيقي>/api/v1/payments/gateway/paymob/webhook`.
- [ ] **HMAC secret** الحي مطابق تمامًا بين لوحة Paymob وappsettings - أي اختلاف
      يعني كل الـ webhooks هترفض بصمت (401).
- [ ] **رابط الـ Redirect** (`Paymob:RedirectionUrl`) يشير لنطاق الفرونت الحقيقي +
      `/payments/callback` (المسار ده بقى معرّف في الفرونت بعد إصلاح المرحلة 7 -
      راجع CHANGELOG).
- [ ] **النطاقات المسموحة (CORS)** في `Cors:AllowedOrigins` تشمل نطاق الإنتاج
      الحقيقي للفرونت (وبس - بدون `localhost` في appsettings.Production).
- [ ] اختبار **معاملة حقيقية بمبلغ صغير** فعليًا (كارت حقيقي لك أنت، مش كارت
      اختبار) على وضع Live قبل الإعلان للمستخدمين، والتأكد من نجاح الـ webhook +
      ظهور الرصيد/تحديث القسط.
- [ ] تأكيد **حساب Paymob مفعّل فعليًا للتحصيل الحقيقي** (KYC/عقد التاجر مكتمل من
      جانب Paymob - ده إجراء إداري خارج نطاق الكود بالكامل).

---

## 4. النسخ الاحتياطي والاستعادة

- **قاعدة البيانات:** استخدم أداة النسخ الاحتياطي المتاحة من لوحة تحكم runasp.net
  لقاعدة الـ SQL Server (عادة نسخ يومي تلقائي + إمكانية نسخة يدوية قبل أي نشر فيه
  migration). احتفظ بنسخة يدوية إضافية قبل أي migration جديدة تحديدًا (القسم 1).
- **الاستعادة:** استعادة نسخة احتياطية لقاعدة بيانات SQL Server القياسية عبر نفس
  لوحة التحكم - راجع توثيق runasp.net للخطوات الدقيقة (تختلف حسب باقة الاستضافة).
- **مفاتيح DataProtection** (`Storage:DataProtectionKeysPath`): ملفات عادية على
  القرص - انسخها ضمن أي نسخة احتياطية للملفات، فقدانها يعني إبطال روابط
  إعادة تعيين كلمة السر/تأكيد الإيميل الصادرة، مش أكتر (مش بيانات مالية).
- **الأفاتارات** (`Storage:AvatarsRootPath`): ملفات صور عادية - نسخها احتياطيًا
  اختياري (فقدانها يعني رجوع لصورة افتراضية، مش فقدان بيانات حرجة).

---

## 5. خطة التراجع (Rollback)

لو ظهرت مشكلة بعد نشر جديد:

1. **لو المشكلة في الكود فقط (بدون migration جديدة):** ارجع لنسخة النشر السابقة
   مباشرة (استعادة آخر نسخة ملفات منشورة، أو إعادة نشر آخر commit مستقر على
   `main`/الفرع المنشور فعليًا).
2. **لو فيه migration جديدة اتطبّقت:** التراجع عن الكود وحده مش كافي لو الـ
   migration غيّرت شكل يعتمد عليه الكود القديم بشكل كاسر. الخيارات:
   - لو الـ migration **إضافية بحتة** (عمود/index جديد لا يتعارض مع الكود القديم -
     زي التغييرين في القسم 1.1 بالظبط): التراجع عن الكود وحده آمن، والعمود/الـ
     index الجديد يفضل موجود بلا ضرر لحد ما تحاول تاني.
   - لو الـ migration غيّرت/حذفت حاجة الكود القديم يعتمد عليها: لازم تطبيق
     migration تراجع (`dotnet ef migrations script <قبل> <الجديدة> ` بترتيب
     عكسي) **قبل** الرجوع للكود القديم، أو الاستعادة من النسخة الاحتياطية
     (القسم 4) لو التراجع البرمجي غير مضمون.
3. **في كل الحالات:** راجع اللوجات (`logs/gam3eya-*.log` + الـ `CorrelationId` في
   أي تقرير خطأ من المستخدمين) لتأكيد سبب المشكلة قبل أي قرار.

---

## 6. قائمة فحص قبل الإطلاق (Pre-launch checklist)

راجع أيضًا **FINAL_REPORT.md** لقائمة كاملة بكل ما تم إصلاحه وما تبقى، لكن كحد
أدنى قبل أي إطلاق فعلي:

- [ ] كل الأسرار الحقيقية المتسربة (راجع AUDIT.md C1) تم تدويرها فعليًا.
- [ ] `dotnet build` و`dotnet test` (المشروعين) يعدّيان محليًا بدون أخطاء.
- [ ] الـ migrations الجديدة (القسم 1.1) اتولّدت واتطبّقت بنجاح على بيئة اختبار
      أولًا، قبل الإنتاج.
- [ ] قرار MediatR (AUDIT.md H7) اتحسم.
- [ ] `ReverseProxy:TrustedProxies` اتأكد منه فعليًا بعد أول نشر (مش بس القيمة
      الافتراضية).
- [ ] قائمة تحويل Paymob للحي (القسم 3) مكتملة بالكامل.
- [ ] نسخة احتياطية حديثة من قاعدة البيانات موجودة قبل الإطلاق.
