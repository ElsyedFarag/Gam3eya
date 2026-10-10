# تشغيل المشروع عبر Docker

## المتطلبات
- Docker + Docker Compose
- على الأقل 2GB رام متاحة لكونتينر SQL Server

## الخطوات

```bash
# 1) انسخ ملف الإعدادات واملأ القيم الحقيقية
cp .env.example .env
# افتح .env وحط فيه القيم الفعلية - راجع src/Gam3eya.API/SECRETS.md
# لشرح كل قيمة وإزاي تجيبها (Paymob, Twilio, SMTP, ...)

# 2) شغّل كل حاجة
docker compose up -d --build

# 3) تابع اللوجات (اختياري)
docker compose logs -f api
```

بعد ما الحاويات تشتغل:
- الفرونت اند: http://localhost
- الـ API: http://localhost:5000 (Swagger على http://localhost:5000/swagger لو `ASPNETCORE_ENVIRONMENT=Development`) - كل الـ endpoints دلوقتي تحت `/api/v1/...` مش `/api/...` (راجع `ApiVersionRouteConvention`)
- فحص الصحة: http://localhost:5000/health/live و http://localhost:5000/health/ready
- Redis: بيشتغل كـ cache داخلي بس (`CachingBehaviour`) - مفيش حاجة محتاجة تتعامل معاه يدويًا

الـ migrations بتتطبق تلقائيًا عند إقلاع الـ API (`dbContext.Database.MigrateAsync()` في `Program.cs`)، وبيانات الـ SuperAdmin بتتزرع تلقائيًا من غير demo data (لأن `ASPNETCORE_ENVIRONMENT=Production` في الـ compose).

## نقاط مهمة
- **الصور الشخصية**: متخزنة في named volume اسمه `avatar-uploads` - مش هتتمسح لو عملت `docker compose down` (لكن هتتمسح لو عملت `docker compose down -v`).
- **قاعدة البيانات**: متخزنة في named volume اسمه `mssql-data` بنفس المنطق.
- **الـ cache (Redis)**: متخزن في `redis-data`، بس ده مجرد cache - مسحه من غير مشكلة، هيرجع يتملى لوحده.
- **VITE_API_BASE_URL**: بيتحط جوه ملفات الفرونت اند وقت الـ build مش وقت التشغيل - لو غيّرته في `.env` لازم تعمل `docker compose up -d --build frontend` تاني (مجرد restart مش هيكفي).
- **CORS**: لو غيّرت الدومين اللي الفرونت اند شغال عليه، لازم تحدّث `Cors__AllowedOrigins__0` (وممكن تضيف `__1`، `__2`، ...) في `.env`.
- **إصدار الـ API (v1)**: كل الـ endpoints بقت تحت `/api/v1/...`. لو عندك أي حاجة خارجية بتنادي الـ API القديم مباشرة (Postman collection، Webhook مسجل في لوحة تحكم Paymob، ...)، لازم تحدّثها - راجع `SECRETS.md` بخصوص `Paymob:NotificationUrl`.
- **إنتاج فعلي**: قبل ما تنشر ده على سيرفر حقيقي، بدّل `MSSQL_SA_PASSWORD` و`JwtSettings__SecretKey` و`SuperAdmin__Password` بقيم قوية فعلية، وحط شهادة HTTPS حقيقية قدام الـ frontend/api (مثلاً عبر Nginx/Traefik reverse proxy أو Cloudflare) - الإعداد ده مبني على افتراض إن فيه reverse proxy هيتولى TLS termination.
