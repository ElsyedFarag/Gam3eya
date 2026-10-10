# الإشعارات اللحظية (SignalR)

الإشعار بيظهر في المتصفح لحظة حفظه بدل ما ينتظر الـ polling (كل 45 ثانية).

## إزاي بيشتغل
1. أي كود بيعمل إشعار عن طريق `NotificationDispatcher` (حوالي 50 مكان) — **من غير أي تعديل**.
2. `RealtimeNotificationInterceptor` (EF) بيلاحظ إضافة صفوف `Notification`، وبعد ما الـ SaveChanges ينجح بس بيبعتها.
3. `SignalRNotificationPublisher` بيبعتها لـ `Clients.User(userId)` → كل تابات وأجهزة المستخدم ده بس.
4. الواجهة (`useRealtimeNotifications` في `AppLayout`) بتحدّث الجرس وتعرض toast.

## قرارات أمان
- الـ Hub **للإرسال من السيرفر فقط** — مفيش methods يستدعيها العميل، فمفيش input يتخرّب.
- التوكن بيتبعت `?access_token=` ومقبول **لمسارات `/hubs` فقط** (REST لسه بيطلب الـ header).
- لأن الـ URL بيتسجّل: رفعنا مستوى `Microsoft.AspNetCore.Hosting.Diagnostics` لـ Warning في Serilog. **لو عندك nginx/Load balancer قدام الـ API** تأكد إن الـ access log مش بيسجل query string لمسار `/hubs`.
- التوكن قصير العمر؛ الاتصال المفتوح بيفضل شغال بعد انتهاء صلاحية التوكن (SignalR مبيعيدش التحقق). تعطيل حساب أو إلغاء جلسة بيقطع الاتصال عند إعادة الاتصال التالية.
- الدفع best-effort: لو فشل مبيفشلش الحفظ (الصف محفوظ، والـ polling شبكة أمان).

## قيود لازم تعرفها
- **instance واحد فقط**: الاتصالات في ذاكرة العملية. لو شغّلت أكتر من instance خلف load balancer لازم Redis backplane (`Microsoft.AspNetCore.SignalR.StackExchangeRedis`) وإلا إشعار اتولّد على instance A مش هيوصل لمستخدم متصل بـ B (هيوصله بالـ polling). Redis موجود في compose.
- WebSocket لازم يتسمح بيه عبر أي reverse proxy (`Upgrade`/`Connection` headers).
- الـ CSP: `connect-src` فيها `API_ORIGIN` (http/https) وده بيغطي `ws/wss` حسب مواصفات CSP3. لو لقيت تقارير انتهاك في `/api/v1/csp-report`، أضف `wss://api-host` صراحة.
- لو الاتصال فشل الواجهة بتكمل عادي بالـ polling.
