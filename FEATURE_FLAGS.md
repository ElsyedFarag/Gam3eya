# Feature Flags

نشر ميزة جديدة تدريجيًا وإيقافها فورًا بدون نشر جديد.

## الاستخدام من الباك إند
```csharp
// في الـ handler (inject IFeatureFlagService):
await _featureFlags.RequireAsync("instant-payouts", cancellationToken); // 403 لو مقفولة للمستخدم ده

// أو شرط عادي:
if (await _featureFlags.IsEnabledAsync("new-fee-calc", defaultValue: false, cancellationToken)) { ... }
```
- ميزة مالهاش سجل في الجدول = **مقفولة** (fail closed) إلا لو مررت `defaultValue: true`.
- ادمج الكود وراء الـ flag أولًا، وبعدين أنشئ الـ flag من `/admin/feature-flags`.

## الاستخدام من الواجهة
```tsx
const enabled = useFeatureFlag('instant-payouts');
<FeatureGate flag="instant-payouts"><NewButton /></FeatureGate>
```
> إخفاء زرار في الواجهة **مش حماية**. أي endpoint حساس لازم يتحقق من الـ flag في الباك إند.

## القواعد
| الحقل | المعنى |
|---|---|
| `isEnabled` | المفتاح الرئيسي. مقفول = مقفول للجميع |
| `adminsOnly` | للأدمن/SuperAdmin فقط (تجربة داخلية) — النسبة تتجاهل |
| `rolloutPercentage` | 0-100 من المستخدمين المسجّلين. ثابت لكل مستخدم، ورفع النسبة بيضيف مستخدمين ولا يشيل حد |

## الإطلاق المقترح
1. أنشئها (تبدأ مقفولة) → 2. فعّلها + `adminsOnly` → 3. شيل `adminsOnly` وخلّي 5% → 4. 25% → 50% → 100% → 5. بعد أسبوع هادي احذف الـ flag من الكود.

## الإيقاف الطارئ (Kill switches)
ثلاث flags خاصة بتوقف حركة الفلوس فورًا من `/admin/feature-flags` (قسم "الإيقاف الطارئ"، SuperAdmin بس):

| المفتاح | بيوقف |
|---|---|
| `pause-withdrawals` | طلبات السحب الجديدة + **الموافقة** على المعلّق (الرفض/الاسترداد شغال) |
| `pause-topups` | بدء أي شحن جديد للمحفظة (كل الوسائل) |
| `pause-wallet-payments` | دفع الأقساط من المحفظة |

معناها معكوس: **مفعّلة = موقوف**. غير الموجودة أو المقفولة = شغّال عادي، فإنشاء الـ flag نفسه مش بيوقف حاجة. **مش بتوقف** (عمدًا): webhook بايموب (الفلوس اتحركت فعلًا ولازم تتسجل) ولا استرداد سحب مرفوض ولا عرض الرصيد. جديد في الكود؟ استخدم `await flags.EnsureNotPausedAsync(EmergencyControls.PauseX, "رسالة", ct)`.

## ملاحظات
- التعديل لـ **SuperAdmin** فقط، وكل تعديل بيتسجل في سجل التدقيق (`FeatureFlagCreated/Updated`).
- التغيير بيظهر خلال 30 ثانية (cache داخل كل instance) + دقيقة في متصفح المستخدم.
- الـ migration مطلوبة (جدول `FeatureFlags`).
