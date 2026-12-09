# المحاسب المبدع | Creative Accountant

مشروع نظام محاسبي متعدد الصناديق والعملات، مع مزامنة محلية عبر Wi-Fi ومزامنة سحابية لاحقاً.

## حالة المستودع
هذه دفعة تأسيسية لتهيئة البناء الآلي عبر GitHub Actions. لا تحتوي هذه الدفعة وحدها على نسخة EXE أو APK نهائية.

## التقنيات المستهدفة
- Windows: Visual Basic .NET WinForms.
- Android: .NET MAUI (C#)، لأن MAUI لا يدعم Visual Basic لبناء Android.
- Database/API: PostgreSQL + ASP.NET Core API (مرحلة لاحقة).

## البناء
من تبويب Actions شغّل workflow المسمى Build Creative Accountant. ستُرفع مخرجات البناء كـ artifacts عند نجاحها.

## تنبيه
لا تضع كلمات مرور أو مفاتيح API داخل المستودع. استخدم GitHub Secrets عند ربط الخدمات الخارجية.