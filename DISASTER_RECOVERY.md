# خطة التعافي من الكوارث (DR)

> الهدف: لو السيرفر أو قاعدة البيانات راحت، نرجّع المنصة **بدون فقدان فلوس أو هويات**، وبوقت نعرفه مسبقًا — مش نكتشف وقت الكارثة إن النسخة الاحتياطية مبتشتغلش.
> الحالة قبل الجولة دي: النسخ الاحتياطي معتمد على لوحة الاستضافة فقط، ومفيش اختبار استعادة فعلي، ومفيش ذكر لنسخ **وثائق الـ KYC** (أحساس بيانات في النظام).

## 1. إيه اللي لازم يتحفظ

| الأصل | أين | لو ضاع | أهميته |
|---|---|---|---|
| قاعدة بيانات SQL Server (`Gam3eyaDb`) | volume `mssql-data` / DB الاستضافة | تضيع الأرصدة والجمعيات والمدفوعات | 🔴 حرجة |
| وثائق الـ KYC (صور البطاقات) | volume `kyc-uploads` / `Storage:KycRootPath` | تضيع وثائق التحقق (مسجلين في DB كمسارات بس) | 🔴 حرجة + **حساسة** (لازم تشفير) |
| مفاتيح DataProtection | `Storage:DataProtectionKeysPath` | تبطل روابط الإيميل/الباسورد الصادرة | 🟡 متوسطة |
| الأفاتارات | volume `avatar-uploads` | صور افتراضية | 🟢 اختيارية |
| الأسرار (`.env`، JWT key، Paymob، SMTP) | مدير أسرار / `.env` | مفيش تشغيل | 🔴 احتفظ بنسخة في **password manager** منفصلة |
| الكود | Git | — | مضمون بالـ repo |

## 2. أهداف مقترحة (راجعها واعتمدها)
- **RPO (أقصى فقدان بيانات):** 24 ساعة كبداية بنسخة يومية. لمنصة فلوس الأفضل **≤ 1 ساعة** بنسخ log (`BACKUP LOG`) — خطوة لاحقة بعد ما الأساس يثبت.
- **RTO (أقصى وقت رجوع):** 4 ساعات كهدف أولي. **الرقم الحقيقي يطلع من تقرير الـ drill** (`ops/drill-reports/`) — استبدل التقدير بيه.

## 3. النسخ الاحتياطي
```bash
# يوميًا الساعة 2 فجرًا (crontab -e)
0 2 * * * cd /opt/gam3eya && MSSQL_SA_PASSWORD="$(cat /etc/gam3eya/sa.pw)" \
  BACKUP_PASSPHRASE_FILE=/etc/gam3eya/backup.pass ops/backup.sh >> /var/log/gam3eya-backup.log 2>&1
```
- `ops/backup.sh` بياخد: DB (ضغط + checksum) + KYC + الأفاتارات، **ويشفّرها AES-256** لو حددت `BACKUP_PASSPHRASE_FILE` (اعمله — الـ KYC بيانات هوية).
- **النسخة على نفس الجهاز ≠ نسخة احتياطية.** انسخ `backups/` لمكان تاني بعد كل تشغيل (object storage / سيرفر تاني) — مثلًا `rclone sync backups remote:gam3eya-backups`.
- الاحتفاظ: 14 نسخة محليًا (`BACKUP_KEEP`)، ويفضّل شهريًا لمدة 12 شهر خارج الجهاز.
- **حافظ على الـ passphrase في مكانين مختلفين غير السيرفر.** من غيرها النسخ المشفرة ملهاش قيمة.
- لو الاستضافة runasp.net: نسخ لوحة التحكم بتغطي الـ DB بس — **اسأل الدعم عن**: وتيرتها، مدة الاحتفاظ، هل بتتنقل برا الاستضافة، وإزاي تستعيد. ومحتاج تنسخ ملفات KYC والمفاتيح بنفسك.

## 4. اختبار الاستعادة (Restore Drill) — **كل ربع سنة + بعد أي تغيير كبير في النسخ**
```bash
ops/restore-drill.sh backups/<stamp>/Gam3eyaDb.bak.enc /etc/gam3eya/backup.pass
```
بيعمل في container مؤقت (مش بيلمس الإنتاج): `RESTORE VERIFYONLY` → `RESTORE` → `DBCC CHECKDB` → **فحوص سلامة الفلوس** (`ops/sql/integrity-checks.sql`: الرصيد = مجموع القيود، لا أرصدة سالبة، كل سحب مرفوض اتردّ مرة، ...).
يكتب تقرير في `ops/drill-reports/` — **احتفظ بيه كدليل**. أكواد الخروج: `0` سليم، `1` فشل الاستعادة، `2` اتسترجعت بس الأرقام مش متسقة.
بعد الـ drill **جرّب بنفسك مرة واحدة** استعادة وثائق KYC (فك التشفير + `tar -xzf`) وافتح ملف.

## 5. إجراء الاستعادة الفعلية (docker)
1. **وقف الكتابة:** `docker compose stop api frontend` (سيب `sqlserver` شغال لو لسه سليم).
2. **حدّد النقطة:** آخر نسخة سليمة (مش بالضرورة الأحدث لو الحادثة فساد بيانات).
3. فك التشفير: `openssl enc -d -aes-256-cbc -pbkdf2 -in Gam3eyaDb.bak.enc -out Gam3eyaDb.bak -pass file:/etc/gam3eya/backup.pass`
4. انسخ الملف جوه الـ container واستعد:
   ```bash
   docker cp Gam3eyaDb.bak gam3eya-sqlserver:/var/opt/mssql/restore.bak
   docker exec gam3eya-sqlserver /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C \
     -Q "ALTER DATABASE [Gam3eyaDb] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; RESTORE DATABASE [Gam3eyaDb] FROM DISK=N'/var/opt/mssql/restore.bak' WITH REPLACE; ALTER DATABASE [Gam3eyaDb] SET MULTI_USER;"
   ```
5. استعد KYC/الأفاتارات: `docker run --rm -v gam3eya_kyc-uploads:/data -v "$PWD":/b alpine tar -xzf /b/kyc-uploads.tar.gz -C /data`
6. شغّل `ops/sql/integrity-checks.sql` على القاعدة المستعادة (كل شيء لازم 0).
7. `docker compose up -d` ثم تحقق: `/health/ready` = Healthy.
8. **بعد الاستعادة — أهم خطوة مالية:** أي دفعة Paymob حصلت بين وقت النسخة والانهيار **مش موجودة عندك**. صالحها يدويًا من لوحة Paymob (Transactions) مقابل الـ `WalletTopUpTransactions`/`PaymentGatewayTransactions` وبلّغ العملاء المتأثرين. نفس الشيء لأي سحب اتراجع/اتصرف.
9. أعلِم المستخدمين (قالب في `INCIDENT_RUNBOOK.md`) وسجّل الحادثة.

## 6. مش مغطى لسه (مقصود)
- نسخ `BACKUP LOG` / استعادة لنقطة زمنية (point-in-time) → RPO أقل من ساعة.
- مكان احتياطي جاهز (standby) → RTO بالدقائق.
- اختبار استعادة تلقائي مجدول في CI (محتاج الوصول للنسخ الخارجية).
