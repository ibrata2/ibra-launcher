# IBRA LAUNCHER | إبرا لانشر
<p align="center"><img src="branding/logo.png" width="160" alt="IBRA Launcher"/></p>

**تخصيص وبرمجة وتطوير إضافات: إبراهيم الخزرجي — [IBRA PROGRAM](https://ibraprogram.netlify.app/)**

تطبيق Windows x64 مستقل مشتق من المشروع المفتوح [Americas Launcher](https://github.com/isaac-btw/AmericasLauncher). يجمع المشغلات في واجهة عربية RTL وإنجليزية، ويحافظ على وظائف المصدر ومجلدات الحفظ والإعدادات. الهوية والأيقونة والخلفيات الأصلية خاصة بإبرا. نسخة Setup للاستخدام على Windows 10/11، ومجلد تثبيت تختاره وأيقونة على سطح المكتب.

## المميزات
- بطاقات المشغلات الأصلية في Americas: Darner، VODKA وRDNA، Larpcity، Original CNF، Larp-AMD، Gimzzy، Larp More Better، Project Kovak، MiniXS، FoxHound، ReVIctory، VIctory Bogdy/SandBar، وثلاثة مشغلات مخصصة، وفق توافر المصادر الأصلية. المصدر في هذه النسخة مؤرشف من commit `72274daff89dab5fd72643f11042f8d9c1f81e4d`؛ Runners تُنزّل أو تُبنى من مستودعات مطوريها الشرعية المنشورة كما يحدد كتالوج المصدر. لا يتم نسخ ملفات الألعاب أو مفاتيحها أو ملفات SDK الخاصة بأجهزة الكونسول.
- صفحات Settings وLaunch وMods وSaves وFolders وRuntime وغيرها من المصدر. احتفظنا بكتالوج المودات الأصلي وأضفنا IBRA NIGHTLIFE حصرياً بقسم Mods.
- مود IBRA NIGHTLIFE 0.1.0-alpha مدمج بحزمة تحقق SHA-256، مع زر التنصيب في مجلد mods الذي تختاره وزر رابط التحميل الرسمي. يحتاج ViceHook 0.31.0+ وViceMenu؛ لا يتم تركيب الـhook تلقائيًا. يحفظ بيانات المود عند إعادة التنصيب، ويحتفظ بنسخة قديمة قبل الاستبدال. المود تجريبي، لم يخضع للاختبار في اللعبة الحقيقية على كل المشغلات.
- ملفات لانشر إبرا وإعداداته منفصلة عن لانشر Americas الأصلي. اختر مسار اللعبة ومجلدات التخزين من Settings. لا تحذف الكاش لمجرد الانتقال بين المشغلات. المشغلات التي تستعمل مجلدات ثابتة قد تبقى على AppData، كما في المصدر.
- التحديث الذاتي يتحقق من هذا المستودع فقط، لا يستبدل إبرا باميريكانس ولا يستعمل مرآة تحديث غير تابعة له.

## التعريب في الإصدار 1.0.1
- Mods > Arabic localization: روابط تحميل تعريب الواجهة والحوارات من المطورين الأصليين إنما وTetn5، مع قائمة المشغلات التي يعلنون دعمها. Darner غير مؤكد.
- Mods > F4 Arabic language: استيراد ملف ar.txt عربي محلي للقائمة المثبتة. يحفظ الملف السابق، ولا يغيّر إعدادات التحكم أو الكاش أو ملفات اللعبة. اختر العربية من إعدادات F4 بعد الاستيراد. ملفات التعريب الخاصة بأطراف أخرى ليست مدمجة في إصدارنا.

## IBRA Darner و IBRA Vodka (v1.0.5)
- مشغلان جديدان في صفحة «تشغيل اللعبة»، لكل واحد بطاقته وخيارات تشغيله ووقت لعبه وسجله واختصاره.
- **IBRA Darner** يشغّل Darner المثبّت عندك ويكمل من الحفظ نفسه، ويمرّر خيارات التشغيل إلى اللعبة (مثل `DARNER_DATA_DIR` لمجلد الحفظ و`DARNER_MODS_DIR` لمجلد المودات).
- **IBRA Vodka** يشغّل Vodka المثبّت عندك بمودات Vodka نفسها، ويحفظ في مجلده الخاص `%LOCALAPPDATA%\ibra-vodka`.
- المحركان من عمل مطوريهما: Darner من TrustNo1-Coder، وVodka من skuza. لا نعيد نشر ملفاتهما؛ التثبيت والتحديث من البطاقة الأصلية.

## VODKA IBRA (v1.0.3)
- من Settings > Launcher settings اختر **Install VODKA IBRA (portable)** لتنزيل تطبيق مكتبة البرامج المستقل، مع التحقق من SHA-256 واختيار مجلد الحفظ. ليس محرك تشغيل ألعاب ولا يستبدل أي مشغّل أو ملفات لعبة.

## IBRA TRAINER (v1.0.4)
- Mods > IBRA TRAINER: مود إبرا المستقل العربي/الإنكليزي مدمج في اللانشر مع زر تنصيب يتحقق من SHA-256 ويحفظ بيانات المود السابق. اختر مجلد mods الفعلي؛ يلزم ViceHook 0.31.0+ وViceMenu. F4 للتراينر وF12 لقائمة المشاريع المنفصلة. نسخة alpha تجريبية؛ لا تغيّر الحفظ أو أي مود آخر. [المصدر والتعليمات](mods/ibra-trainer).

## التثبيت والاستخدام
نزّل Setup.exe من Releases، اختر مسار التثبيت، ثم Next / Install. أو فك ضغط حزمة Windows وشغّل IbraLauncher.exe. اختر ملفات لعبتك التي تملكها قانونيًا، ثم المشغّل من Launch. متطلبات المشغّلات تختلف وقد تحتاج أدوات وبيانات إضافية من مطوريها. للاستخدام الأول تأكد من انتهاء عمليات إعداد المشغّل؛ لا تعطّل الحماية أو تتجاوز تحذيرات الأمان. التطبيق نفسه مشغل إدارة، ليس لعبة أو حزمة ملفات ألعاب. لا ندعم محتوى مسرب أو مقرصن.

## English
A rebranded Windows launcher based on the original Americas Launcher source. Arabic and English UI, original IBRA identity, original runner catalog (official upstream downloads), all inherited mod pages, plus the verified bundled IBRA NIGHTLIFE alpha. The self-update source is this repository. Live compatibility of external runners requires the player's own legitimate game and hardware, and is not guaranteed merely by building the launcher.

## Source and license
The original source and the original license notices are preserved in `src/`, `LICENSE` and `UPSTREAM-README.md`. Original authors remain credited; this fork's changes/branding are developed for Ibrahim Al-Khazraji. Americas Launcher advertises GPL-3.0-only, individual source notices are preserved verbatim. Runners remain independent projects under their respective licenses; we do not relicense or republish their binaries or game assets. `tools/materialize.py` reproduces the customized source from the pinned upstream commit. `branding/` contains original assets. No affiliation with Rockstar Games, Take-Two, or upstream authors.

[صفحة الإصدارات • Releases](https://github.com/ibrata2/ibra-launcher/releases)
