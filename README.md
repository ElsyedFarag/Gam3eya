# Gam3eya (جمعية)

منصة لإدارة "الجمعيات" (ادخار جماعي دوري) - مجموعات، أقساط، ضامنين، محفظة
داخلية، ودفع عبر Paymob (كارت، محفظة موبايل، فوري/Kiosk).

## المعمارية

Clean Architecture على أربع طبقات:

```
src/
  Gam3eya.Domain          كيانات ومنطق أعمال خالص، بدون أي اعتماديات خارجية
  Gam3eya.Application     Commands/Queries (MediatR)، FluentValidation، الواجهات (Interfaces)
  Gam3eya.Infrastructure  EF Core + SQL Server، ASP.NET Identity، Paymob، الخدمات الخلفية
  Gam3eya.Contracts       DTOs وOptions المشتركة بين الطبقات
  Gam3eya.API             Controllers، Middleware، Program.cs، Swagger
frontend/                 React + TypeScript + Vite
tests/                    اختبارات الوحدة (xUnit)
```

التقنيات: ASP.NET Core (net10.0)، EF Core + SQL Server، ASP.NET Identity +
JWT + Refresh Tokens، MediatR، Paymob، Serilog، Swagger.

## المتطلبات

- .NET 10 SDK
- SQL Server (أو LocalDB للتطوير المحلي)
- Node.js 20+ (للفرونت إند)

## الإعداد والتشغيل (Backend)

```bash
cd src/Gam3eya.API
dotnet user-secrets init          # أول مرة فقط - راجع SECRETS.md للقيم المطلوبة
dotnet ef database update         # يطبّق كل الـ migrations على قاعدة البيانات المحلية
dotnet run
```

راجع **[src/Gam3eya.API/SECRETS.md](src/Gam3eya.API/SECRETS.md)** لكل قيمة
سر مطلوبة (JWT، قاعدة البيانات، Paymob، Twilio، VAPID، إلخ) وطريقة ضبطها
عبر User Secrets/متغيرات البيئة - **ممنوع** وضع أي منها في
`appsettings.json` مباشرة.

Swagger متاح على `/swagger` في بيئة التطوير فقط.

## الإعداد والتشغيل (Frontend)

```bash
cd frontend
cp .env.example .env    # اضبط VITE_API_BASE_URL حسب عنوان الـ API عندك
npm install
npm run dev
```

## الاختبارات

```bash
dotnet test tests/Gam3eya.PaymobTests
dotnet test tests/Gam3eya.IntegrationTests
```

- `Gam3eya.PaymobTests`: اختبارات وحدة (منطق خالص، بدون قاعدة بيانات أو
  شبكة) - HMAC، رسائل المحفظة، فحوصات الإعداد، تحويل المبالغ، منطق التأخير
  بتوقيت القاهرة، التحقق من الصور.
- `Gam3eya.IntegrationTests`: اختبارات تكامل حقيقية عبر `WebApplicationFactory`
  (توجيه، `[Authorize]`، FluentValidation، الأخطاء) مع قاعدة بيانات EF Core
  InMemory بدل SQL Server الحقيقي - تغطي دورة تسجيل الدخول/تجديد التوكن
  وكشف إعادة الاستخدام، وIDOR على المحفظة، وتوقيع Webhook، والتحقق من
  المدخلات. راجع `CustomWebApplicationFactory.cs` لتفاصيل الإعداد.

⚠️ **ملاحظة مهمة:** كتبت مشروع `Gam3eya.IntegrationTests` بالكامل في بيئة
بدون .NET SDK ولا وصول لـ NuGet (راجع `AUDIT.md`)، يعني **لم يتم تشغيله
فعليًا ولا التحقق منه بالبناء الفعلي بعد**. راجعت كل مسار/DTO/شكل استجابة
يدويًا مقابل الكود الفعلي بعناية، لكن **لازم تشغّل `dotnet test` عندك
كخطوة أولى قبل الاعتماد عليه**، وصلّح أي خطأ تجميع بسيط لو ظهر.

## Paymob - أرقام وبيانات الاختبار (Sandbox)

هذه القيم خاصة بوضع الاختبار (Test mode) فقط ولا تُستخدم أبدًا مع مفاتيح
Paymob الحية (Live):

| الوسيلة | القيمة | ملاحظة |
|---|---|---|
| محفظة موبايل (Mobile Wallet) | `01010101010` | الرقم الوحيد اللي بينجح فعليًا في الـ sandbox؛ أي رقم تاني بيرجع "الرقم غير مسجَّل على محفظة موبايل" (سلوك متوقع، مش خطأ) |
| MPIN / OTP (لو طلبه Paymob أثناء الاختبار) | `123456` | |
| السحب/الصرف (Payouts staging) | `01023456789` (فودافون كاش) | راجع `SECRETS.md` لتفاصيل بيئة الـ Payouts المنفصلة |

راجع `src/Gam3eya.API/SECRETS.md` لكل تفاصيل ضبط مفاتيح Paymob،
الـ Integration IDs، وربط الـ Webhook.

## التوثيق الإضافي

- **[AUDIT.md](AUDIT.md)** - فحص شامل لجاهزية المشروع للإنتاج (قبل الإصلاحات).
- **[FINAL_REPORT.md](FINAL_REPORT.md)** - ملخص ما تم إصلاحه وما تبقى والمخاطر وقائمة "محتاج مدخلات مني".
- **[DEPLOYMENT.md](DEPLOYMENT.md)** - خطوات الترحيل/النشر على runasp.net، خطة التراجع، وقائمة تحويل Paymob للحي.
- **[src/Gam3eya.API/SECRETS.md](src/Gam3eya.API/SECRETS.md)** - كل الأسرار وطريقة ضبطها.
- **[CHANGELOG.md](CHANGELOG.md)** - سجل التغييرات.
- **[FIXES.md](FIXES.md)** - سجل تاريخي لإصلاحات سابقة على هذا المشروع.
