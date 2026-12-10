# دليل إنتاج APK من الهاتف فقط — Billion Cans Factory

## ما الذي جهزناه؟
- Unity 6.3 LTS `6000.3.30f1`.
- حزمة Input System المطلوبة للتحكم باللمس.
- مشاهد البداية والقائمة واللعب يتم إنشاؤها آلياً وقت البناء؛ لأن النسخة الأصلية لم تتضمن ملفات مشاهد `.unity`.
- سير عمل GitHub Actions يستخدم GameCI لإنتاج APK تجريبي.

## الخطوة 1 — إنشاء مستودع GitHub
✅ **تمت بالفعل**: المستودع موجود على https://github.com/jalal1v2v3v0v-oss/billion-cans-factory
والمشروع كله مرفوع عليه (الفرع main). إن أعدت الرفع يدوياً فتأكد أن المجلدات
`Assets` و`Packages` و`ProjectSettings` و`.github` في جذر المستودع مباشرة.

## الخطوة 2 — تفعيل ترخيص Unity المجاني (تحتاج أي حاسوب ولو مستعاراً)
⚠️ **تغيّر مهم (10 ديسمبر 2026)**: الطريقة القديمة (Workflow يطلب ملف تفعيل)
ألغتها GameCI نهائياً — جرّبناها وفشلت برسالة "This action is no longer
supported". الطريقة الرسمية الحالية تحتاج Unity Hub على أي حاسوب لدقائق:
1. إن لم يكن لديك حساب Unity، أنشئ حساباً مجانياً من متصفح الهاتف على https://id.unity.com.
2. على أي حاسوب (صديق، عائلة، مقهى إنترنت): ثبّت **Unity Hub** وسجّل دخولك بحساب Unity.
3. في Unity Hub: Preferences ← Licenses ← Add ← **Get a free personal license**.
4. انسخ ملف الترخيص `.ulf` من الحاسوب:
   - Windows: `C:\ProgramData\Unity\Unity_lic.ulf`
   - Mac: `/Library/Application Support/Unity/Unity_lic.ulf`
   - Linux: `~/.local/share/unity3d/Unity/Unity_lic.ulf`
5. افتح المستودع على GitHub: Settings ← Secrets and variables ← Actions ← New repository secret، وأضف ثلاثة أسرار:
   - الاسم: `UNITY_LICENSE` — القيمة: محتوى ملف `.ulf` كاملاً كنص.
   - الاسم: `UNITY_EMAIL` — القيمة: بريد حساب Unity.
   - الاسم: `UNITY_PASSWORD` — القيمة: كلمة مرور حساب Unity.
6. سجّل خروجك من Unity Hub على ذلك الحاسوب لتحرير مقعد الترخيص.

**مهم:** لا ترفع ملف `.ulf` إلى ملفات المستودع، ولا ترسله في المحادثة. ضعه فقط في GitHub Secret.

## الخطوة 3 — إنتاج APK
1. افتح Actions.
2. اختر `Build Android APK`.
3. اضغط Run workflow.
4. انتظر حتى تصبح النتيجة خضراء.
5. افتح تشغيل العملية ونزّل Artifact باسم `Billion-Cans-Factory-APK`.
6. فك الضغط على الهاتف وثبّت ملف APK. قد تحتاج للسماح بالتثبيت من هذا المصدر في إعدادات Android.

## ملاحظات مهمة
- هذا APK تجريبي موقّع بمفتاح Debug؛ مناسب للاختبار على الهاتف وليس للنشر كتحديث على Google Play.
- لم يتم اختبار المشروع داخل Unity في هذه البيئة؛ نجاح البناء يتوقف على أن تكون ملفات C# والحزم متوافقة، وستظهر أخطاء Unity في سجل Actions إذا وُجدت.
- لا يوجد ملف APK حتى الآن. لا يُنتج إلا بعد إكمال خطوات GitHub ونجاح عملية البناء.
- استخدم مستودعاً عاماً فقط إذا كنت مرتاحاً لأن ملفات المشروع ستكون مرئية للعموم. لا تضع كلمات مرور أو مفاتيح توقيع أو ملفات ترخيص داخل المستودع.
