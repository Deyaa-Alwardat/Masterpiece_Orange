# Core Routes Smoke-Test Checklist

قائمة فحص يدوية وآلية للمسارات الأساسية في `NEXUS_Masterpiece_Orange` (بدون أي حزم خارجية).

## 1. تشغيل الاختبار الآلي (Read-Only / لا يغيّر قاعدة البيانات)

1. شغّل المشروع محلياً (`https://localhost:7184`).
2. افتح PowerShell داخل مجلد المشروع ونفّذ:

```powershell
.\scripts\test-core-routes.ps1 -BaseUrl https://localhost:7184
```

> إذا كان السيرفر يستخدم شهادة محلية غير موثوقة في PowerShell 5.1، أضف `-SkipCertificateCheck`.

يتحقق السكريبت تلقائياً من:
- **الصفحات العامة (200 OK):** `/`، `/Home/About`، `/Home/Contact`، `/Home/Legal`، `/Home/Experts`، `/Home/Services`، `/Spaces/Spaces`، `/Users/Account/Login`، `/Users/Account/Register`، `/Users/Account/ForgotPassword`.
- **نقاط JSON العامة (200 OK):** `/Home/Session`، `/AI/Assistant/Context`، `/AI/ExpertBooking/Catalog`، `/api/v1/offers`.
- **حماية البوابات الخاصة (302 → `/Users/Account/Login`):** `/Users/Dashboard`، `/Experts/Dashboard`، `/Owners/Dashboard`، `/Companies/Dashboard`، `/Admin/Dashboard`، `/Payments/Subscriptions`، `/Promotions`.
- **حماية الـ APIs الخاصة (401):** `/api/v1/admin/dashboard`، `/api/v1/pass`، `/api/v1/wallet/top-ups/mine`، `/api/v1/earnings`، `/api/v1/messages/threads`، `/Common/Notifications/Feed`.
- **تحويلات `/pages/*.html` القديمة وحجب غير المعروف بـ `404`.**
- **ترويسات الأمان:** `X-Content-Type-Options`، `X-Frame-Options`، `Referrer-Policy`، `Permissions-Policy`، `Cross-Origin-Opener-Policy`.
- **عدم تكرار خطأ تسجيل الخروج (405):** `POST /Users/Account/LogoutConfirmed` بدون Antiforgery يرجع `400` وليس `405`.

## 2. فحص يدوي سريع بعد تسجيل الدخول

- [ ] **Sign out من `_Layout.cshtml`:** افتح `/Payments/Subscriptions` واضغط **Sign out** → يجب تسجيل الخروج بدون خطأ `405`.
- [ ] **عزل الأدوار:** حاول فتح `/Admin/Dashboard` بحساب `user` → يجب الرفض (`/Users/Account/Denied`).
- [ ] **استعادة كلمة المرور:** تأكد أن الرابط يعمل خلال **دقيقتين** وينتهي بعدها، ويُستخدم مرة واحدة فقط.
- [ ] **الرسائل (`MemberMessagesService`):** تأكد ظهور الفاصلة `·` بشكل صحيح بجانب `B-` و`S-`.
- [ ] **اجتماعات الشركات (`/Companies/Meetings`):** تأكد ظهور الأيقونات `·` و`◷` و`↗` بدون رموز معطوبة.
- [ ] **PayPal Sandbox popup:** تأكد أن نافذة الدفع ما زالت تفتح وتعود بشكل سليم مع `Cross-Origin-Opener-Policy: same-origin-allow-popups`.
- [ ] **Rate Limiting:** أرسل أكثر من 12 طلباً في دقيقة إلى `POST /api/v1/offers/validate` → يجب رجوع `429` مع `Retry-After`.
