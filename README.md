# 3D File Viewer

A small, fast Windows viewer for 3D printing and engineering files. Thumbnails in File Explorer, no side panel, no admin rights, works offline.

عارض ويندوز صغير وسريع لملفات الطباعة ثلاثية الأبعاد والهندسة. صور مصغّرة داخل مستكشف الملفات، بدون لوحة جانبية، وبدون صلاحيات أدمن، ويعمل بدون إنترنت.

**[Download / تنزيل](https://github.com/music-dj/3d-file-viewer/releases/latest)** | [العربية](#العربية) | [English](#english)

![A coloured STEP part open in the viewer](docs/step.png)

![G-code toolpaths, zoomed in](docs/gcode.png)

---

## العربية

<div dir="rtl">

### التثبيت

1. افتح [صفحة التنزيل](https://github.com/music-dj/3d-file-viewer/releases/latest) ونزّل ملف `3DFileViewer-Setup`.
2. شغّله واضغط **Install**. يُثبَّت لحسابك فقط ولا يطلب موافقة الأدمن.
3. ليصبح البرنامج الافتراضي: كلك يمين على ملف 3D، ثم **Open with**، ثم **Choose another app**، واختر **3D File Viewer** واضغط **Always**.

إذا كنت لا تريد التثبيت، نزّل نسخة `portable` وفك ضغطها وشغّل `3DFileViewer.exe`.

البرنامج غير موقّع رقمياً، لذلك قد يعرض ويندوز تحذير SmartScreen عند أول تشغيل. تأكد أنك نزّلته من هذه الصفحة، ثم اختر **More info** وبعدها **Run anyway**.

لإزالة البرنامج: الإعدادات، ثم التطبيقات، ثم 3D File Viewer.

### الصور المصغّرة

بعد التثبيت يعرض مستكشف الملفات صورة لكل ملف 3D بدل الأيقونة، بألوان الملف نفسه. اختر عرض **Large icons** أو أكبر.

- ملف 3MF المحفوظ من Bambu Studio أو OrcaSlicer تظهر له الصورة المخزونة داخله، وفيها ألوان التلوين. إذا لم توجد صورة يُرسم المجسم بألوانه.
- الملفات الأكبر من 200 ميغابايت، أو التي يحتاج رسمها أكثر من 20 ثانية، تبقى بأيقونتها.
- الألوان والصور المحفوظة في ملفات منفصلة (مثل `.mtl` مع OBJ) لا تظهر في الصورة المصغّرة، وملف GLTF الذي بياناته في ملف `.bin` منفصل يبقى بأيقونته.
- لإيقافها: **More** ثم **Remove from "Open with" and thumbnails**. ويرجع لكل صيغة البرنامج الذي كان يرسمها قبلنا.

### التحديثات

عند كل تشغيل يسأل البرنامج GitHub مرة واحدة عن آخر إصدار، ولا يرسل أي معلومات عنك أو عن ملفاتك. إذا وُجد إصدار أحدث يظهر زر أزرق **Update to** في الشريط: اضغطه فينزّل المثبّت ويتأكد من بصمته SHA-256 ويحدّث ثم يفتح البرنامج من جديد. في نسخة `portable` يفتح الزر صفحة التنزيل.

### التحكم

| الحركة | الطريقة |
| --- | --- |
| تدوير | سحب بالزر الأيسر |
| تحريك (بان) | سحب بالزر الأوسط أو الأيمن، أو Shift مع الأيسر |
| تقريب باتجاه المؤشر | عجلة الماوس |
| ملء النافذة بالمجسم | نقرتان، أو F |
| الاتجاهات | 0 زاوية، 1 أمام، 3 يمين، 7 أعلى. مع Ctrl للجهة المقابلة |
| الحواف، الشبكة، تبديل المحور العلوي | E ثم G ثم U |
| الملف السابق أو التالي في المجلد | السهم الأيسر أو الأيمن |
| فتح، إعادة تحميل، ملء الشاشة، مساعدة | Ctrl+O و F5 و F11 و F1 |

### الصيغ

- **الطباعة:** STL و 3MF (ومنها مشاريع Bambu Studio و OrcaSlicer) و OBJ و AMF و PLY و G-code
- **الهندسة:** STEP و IGES و BREP و XBF و FCStd و IFC و DXF و NC
- **المجسمات والمشاهد:** GLB و GLTF و FBX و DAE و 3DS و OFF و WRL و X و DRC و USD و ABC
- **البيانات:** VTK و VTP و VTU و PTS و PCD و LAS و LAZ

الصيغ التي لها اختبار آلي في هذا المشروع: STL و 3MF و OBJ و AMF و PLY و G-code و STEP و DXF و NC و GLB و OFF و WRL. البقية يقرؤها محرك F3D ولم نختبرها هنا بعد.

**غير مدعوم:** SolidWorks و DWG و Rhino 3DM و bgcode. صدّرها إلى STEP أو STL أو 3MF. ولا تُرسم النصوص والأبعاد والتهشير ومجسمات ACIS داخل DXF.

### المتطلبات

ويندوز 10 (إصدار 1903 أو أحدث) أو ويندوز 11، بنظام 64 بت، وكرت شاشة يدعم OpenGL. جُرّب على ويندوز 11.

### الرخصة

كود هذا المشروع برخصة [MIT](LICENSE): يمكنك استخدامه وتعديله ونشره مع إبقاء نص الرخصة. محرك F3D والمكتبات المرفقة معه لها رخصها الخاصة، وهي في مجلد `licenses` داخل كل تنزيل.

</div>

---

## English

### Install

1. Open the [download page](https://github.com/music-dj/3d-file-viewer/releases/latest) and get `3DFileViewer-Setup`.
2. Run it and press **Install**. It installs for your account only and never asks for an administrator.
3. To make it the default, right-click a 3D file, choose **Open with**, then **Choose another app**, pick **3D File Viewer** and press **Always**.

To skip installing, download the `portable` zip, extract it and run `3DFileViewer.exe`.

The program is not code-signed, so Windows may show a SmartScreen warning the first time. Check that you downloaded it from this page, then choose **More info** and **Run anyway**.

To remove it: Settings, Apps, 3D File Viewer.

### Thumbnails

After installing, File Explorer shows a picture of each 3D file instead of an icon, in the file's own colours. Use **Large icons** or bigger.

- A 3MF saved by Bambu Studio or OrcaSlicer shows the picture stored inside it, painted colours included. Without one, the model is drawn in its colours.
- Files over 200 MB, or that take more than 20 seconds to draw, keep their icon.
- Colours and textures kept in separate files (such as `.mtl` for OBJ) are not in the thumbnail, and a GLTF whose data is in a separate `.bin` keeps its icon.
- To turn them off: **More**, then **Remove from "Open with" and thumbnails**. Each file type goes back to the program that drew it before.

### Updates

Each time it starts, the viewer asks GitHub once for the latest version. It sends nothing about you or your files. When there is a newer one, a blue **Update to** button appears in the bar: it downloads the installer, checks its SHA-256, updates and opens the viewer again. In a `portable` copy the button opens the download page.

### Controls

| Action | Input |
| --- | --- |
| Rotate | Left drag |
| Pan | Middle drag, right drag, or Shift + left drag |
| Zoom to the cursor | Wheel |
| Fit | Double-click or F |
| Views | 0 angled, 1 front, 3 right, 7 top. Ctrl gives the opposite side |
| Edges, grid, swap Y/Z up | E, G, U |
| Previous / next file in the folder | Left / Right |
| Open, reload, full screen, help | Ctrl+O, F5, F11, F1 |

### Formats

- **Printing:** STL, 3MF (including Bambu Studio and OrcaSlicer projects), OBJ, AMF, PLY, G-code
- **Engineering:** STEP, IGES, BREP, XBF, FCStd, IFC, DXF, NC
- **Scenes:** GLB, GLTF, FBX, DAE, 3DS, OFF, WRL, X, DRC, USD, ABC
- **Data:** VTK, VTP, VTU, PTS, PCD, LAS, LAZ

Covered by this project's automated test: STL, 3MF, OBJ, AMF, PLY, G-code, STEP, DXF, NC, GLB, OFF and WRL. The others are read by the F3D engine and have not been tested here yet.

**Not supported:** SolidWorks, DWG, Rhino 3DM and bgcode. Export those to STEP, STL or 3MF. DXF text, dimensions, hatches and ACIS solids are not drawn.

### Requirements

64-bit Windows 10 (version 1903 or later) or Windows 11, with OpenGL graphics. Tested on Windows 11.

### Build it yourself

No SDK is needed: the C# compiler is part of Windows. The first build downloads the F3D engine (69 MB) and checks its SHA-256.

    .\build.ps1 -Bump none               builds the current version into dist\
    .\build.ps1 -Note "What changed"     raises 1.0.0 to 1.0.1 and writes CHANGELOG.md
    .\build.ps1 -Bump minor              1.0.1 to 1.1.0
    .\build.ps1 -Quick                   compiles only, for testing
    .\tests\run-tests.ps1                checks a sample of each main format (needs Python)
    .\tests\thumbnails.ps1              checks thumbnails, registration and the update check (needs Python)

The version lives only in `VERSION`.

### Code

- `src\Renderer.cs` engine thread, loading, colours per format
- `src\OrbitCamera.cs` rotate, pan, zoom
- `src\MainForm.cs` window and shortcuts
- `src\GCode.cs`, `ThreeMf.cs`, `Dxf.cs`, `Amf.cs` our own readers; everything else is read by F3D
- `src\Shell.cs` "Open with", thumbnail registration, Start menu, uninstall
- `src\Update.cs` update check and download
- `thumbs\Thumbnails.cs` the library File Explorer loads; it runs `3DFileViewer.exe --thumb`
- `setup\Setup.cs` installer

### License and credits

This project's own code is under the [MIT license](LICENSE).

The 3D engine is [F3D](https://github.com/f3d-app/f3d) 4.0.1 (BSD-3-Clause), which builds on VTK, Open CASCADE and others. Their licenses ship in the `licenses` folder of every download.
