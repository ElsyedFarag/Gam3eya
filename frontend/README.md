# جمعية | Gam3eya Frontend

فرونت اند احترافي بالكامل باللغة العربية (RTL) لمشروع **Gam3eya API** (.NET 8 Clean Architecture)، مبني بـ **React 19 + Vite + TypeScript + Tailwind CSS v4**.

## المميزات

- **عربي بالكامل (RTL)** مع خطوط Tajawal + IBM Plex Sans Arabic
- هوية بصرية مميزة (ألوان "نيلي" Nile teal + ذهبي Gold)
- ربط كامل مع كل نقاط الـ API: المصادقة، الجمعيات، الأعضاء، الدورات، الأقساط، الدفعات، المستحقات، الدعوات، الإشعارات، سجلات التدقيق، التقارير
- تجديد تلقائي للـ Access Token عبر Refresh Token (axios interceptors)
- React Query لإدارة حالة البيانات والتخزين المؤقت
- Zustand لإدارة حالة تسجيل الدخول
- تصميم متجاوب بالكامل (Mobile / Tablet / Desktop)

## التشغيل محليًا

### 1. تثبيت الحزم

```bash
npm install
```

### 2. إعداد رابط الـ API

عدّل ملف `.env` (أو انسخه من `.env.example`):

```env
VITE_API_BASE_URL=https://localhost:7165/api
```

غيّر الرابط ده لو الباك اند شغال على بورت مختلف (شوف `Properties/launchSettings.json` في مشروع الـ API).

### 3. تفعيل CORS في الباك اند

لازم تضيف رابط الفرونت اند (`http://localhost:5173` افتراضيًا) في إعدادات CORS بتاعة الـ API، في `appsettings.json` أو الـ User Secrets:

```json
"Cors": {
  "AllowedOrigins": ["http://localhost:5173"]
}
```

### 4. تشغيل السيرفر المحلي

```bash
npm run dev
```

هيفتح المشروع على `http://localhost:5173`.

### 5. بناء نسخة الإنتاج

```bash
npm run build
```

الملفات النهائية هتتحط في مجلد `dist/`.

## هيكل المشروع

```
src/
  lib/            # types.ts (كل الـ DTOs), api.ts (axios client), utils.ts (تنسيق وترجمة)
  store/          # authStore.ts (Zustand)
  hooks/          # React Query hooks لكل Feature
  components/
    ui/           # مكونات عامة (Button, Card, Modal, Table...)
    layout/       # Sidebar, Topbar, AppLayout
  pages/
    auth/         # تسجيل الدخول، إنشاء حساب، نسيت كلمة المرور...
    groups/       # قائمة الجمعيات + تفاصيل الجمعية (بكل التبويبات)
    installments/ # الأقساط المتأخرة والقادمة
    invitations/  # دعواتي
    notifications/
    audit/        # سجلات التدقيق (SuperAdmin/Admin فقط)
```

## ملاحظات مهمة

- الباك اند لازم يكون شغال ومفعّل عليه HTTPS بشهادة تطوير موثوقة (`dotnet dev-certs https --trust`) عشان الـ axios يقدر يتصل من غير مشاكل SSL.
- إضافة/دعوة عضو بتطلب الـ `User ID` (GUID) الخاص بالمستخدم مباشرة، حسب شكل الـ API الحالي.
- تحميل إيصالات الدفع (Receipt PDF) بيستخدم QuestPDF من جانب الباك اند.
