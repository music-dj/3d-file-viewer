using System;
using System.IO;
using System.Threading;

class LoadResult { public string Path, Error, Summary; public double Seconds; }

// Owns the F3D engine. Everything that touches it runs on one background thread,
// so opening a large file never freezes the window. Frames are drawn only when something changed.
class Renderer
{
    public event Action<LoadResult> Loaded;
    public event Action<string> Failed;

    readonly object gate = new object();
    readonly AutoResetEvent wake = new AutoResetEvent(false);
    readonly OrbitCamera camera = new OrbitCamera();
    IntPtr options, window, scene, view, dc;
    Geometry own;
    static F3D.LogFn log;

    // Requests from the window thread. Fast mouse moves add up into one frame.
    int width, height, zoomX, zoomY;
    double rotateX, rotateY, panX, panY, zoom;
    string openPath, setView;
    bool resized, fit, dirty, edges, grid, flipUp, stylesChanged, zUp = true, hasModel, flat;

    public void Start(IntPtr hwnd, int w, int h)
    {
        width = w; height = h; resized = true;
        var t = new Thread(() => Run(hwnd)) { IsBackground = true, Name = "render" };
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
    }

    void Post(Action change) { lock (gate) change(); wake.Set(); }
    public void Open(string path) { Post(() => openPath = path); }
    public void Resize(int w, int h) { Post(() => { width = w; height = h; resized = true; }); }
    public void Rotate(int dx, int dy) { Post(() => { rotateX += dx; rotateY += dy; }); }
    public void Pan(int dx, int dy) { Post(() => { panX += dx; panY += dy; }); }
    public void Zoom(double notches, int x, int y) { Post(() => { zoom += notches; zoomX = x; zoomY = y; }); }
    public void Fit() { Post(() => fit = true); }
    public void View(string name) { Post(() => setView = name); }
    public void FlipUp() { Post(() => flipUp = true); }
    public void Style(bool showEdges, bool showGrid) { Post(() => { edges = showEdges; grid = showGrid; stylesChanged = true; }); }
    public void Redraw() { Post(() => dirty = true); }

    void Run(IntPtr hwnd)
    {
        try
        {
            dc = Win32.CreateGL(hwnd);
            Create(false);
            while (true) { Step(); wake.WaitOne(); }
        }
        catch (Exception x) { if (Failed != null) Failed(x.Message); }
    }

    void Create(bool offscreen)
    {
        log = (level, message) => { };   // keeps engine messages off the console
        F3D.f3d_log_set_verbose_level(4, 0);
        F3D.f3d_log_forward(log);
        F3D.f3d_engine_autoload_plugins();
        IntPtr engine = offscreen ? F3D.f3d_engine_create(1) : F3D.f3d_engine_create_external_wgl();
        if (engine == IntPtr.Zero) throw new Exception("The 3D engine could not start. Update the graphics driver and try again.");
        options = F3D.f3d_engine_get_options(engine);
        window = F3D.f3d_engine_get_window(engine);
        scene = F3D.f3d_engine_get_scene(engine);
        view = F3D.f3d_window_get_camera(window);
        Set("render.background.color", "0.435,0.494,0.553");
        Set("render.effect.antialiasing.mode", "fxaa");
        Set("render.grid.color", "0.16,0.22,0.29");
        Set("render.light.intensity", "1.7");
        Set("ui.axis", "true");
    }

    void Set(string name, string value) { F3D.f3d_options_set_as_string_representation(options, F3D.Utf8(name), F3D.Utf8(value)); }
    void Unset(string name) { F3D.f3d_options_remove_value(options, F3D.Utf8(name)); }

    void Step()
    {
        string path, named; bool draw, refit, flip, styles, sized; int w, h, zx, zy; double rx, ry, px, py, z;
        lock (gate)
        {
            path = openPath; named = setView; refit = fit; flip = flipUp; styles = stylesChanged; sized = resized;
            w = width; h = height; zx = zoomX; zy = zoomY; rx = rotateX; ry = rotateY; px = panX; py = panY; z = zoom;
            draw = dirty || refit || flip || styles || sized || named != null || rx != 0 || ry != 0 || px != 0 || py != 0 || z != 0;
            openPath = setView = null; rotateX = rotateY = panX = panY = zoom = 0;
            fit = flipUp = stylesChanged = resized = dirty = false;
        }
        if (sized) F3D.f3d_window_set_size(window, Math.Max(1, w), Math.Max(1, h));
        if (styles) ApplyStyles();
        if (path != null)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            LoadResult result = Load(path);
            Draw();
            result.Seconds = clock.Elapsed.TotalSeconds;
            if (Loaded != null) Loaded(result);
            return;
        }
        if (!hasModel) { if (draw) Draw(); if (sized) Draw(); return; }
        if (flip) { zUp = !zUp; ApplyUp(); refit = true; }
        if (named != null) { camera.SetView(named); refit = true; }
        if (refit) camera.Fit(view);
        if (rx != 0 || ry != 0) camera.Rotate(rx, ry);
        if (px != 0 || py != 0) camera.Pan(px, py, h);
        if (z != 0) camera.Zoom(z, zx, zy, w, h);
        if (draw) Draw();
        if (sized) Draw();   // the driver resizes its back buffer only on swap, so the first frame can land at the old size
    }

    void Draw()
    {
        if (hasModel) { F3D.CameraState s = camera.State; F3D.f3d_camera_set_state(view, ref s); }
        F3D.f3d_window_render(window);
        if (dc != IntPtr.Zero) Win32.SwapBuffers(dc);
    }

    void ApplyStyles() { Set("render.show_edges", edges ? "true" : "false"); Set("render.grid.enable", grid ? "true" : "false"); }
    void ApplyUp() { Set("scene.up_direction", zUp ? "+Z" : "+Y"); camera.SetUp(zUp); }

    LoadResult Load(string path)
    {
        var r = new LoadResult { Path = path };
        F3D.f3d_scene_clear(scene);
        if (own != null) { own.Dispose(); own = null; }
        hasModel = false;
        try
        {
            if (!File.Exists(path)) { r.Error = "The file is no longer there. It may have been moved or renamed."; return r; }
            if (new FileInfo(path).Length == 0) { r.Error = "The file is empty (0 bytes). Export or copy it again."; return r; }
            using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) { }

            string ext = Formats.Ext(path);
            bool ok, mismatch = false;
            zUp = Formats.IsZUp(path); ApplyUp();
            flat = false;
            own = ReadOwn(path, ext);
            Look(path, ext);
            if (own != null)
            {
                if (own.IsEmpty)
                {
                    r.Error = Formats.IsGCode(path) ? "No toolpath moves were found in this G-code." : "The file opened but contains no 3D geometry.";
                    return r;
                }
                r.Summary = own.Summary;
                ok = own.AddTo(scene);
            }
            else
            {
                if (ext == "brp") Set("scene.force_reader", "BREP"); else Unset("scene.force_reader");
                Set("scene.skip_content_check", "false");
                int verdict = F3D.f3d_scene_supports(scene, F3D.Utf8(path));   // 0 supported, 1 unknown extension, 2 unexpected contents
                if (verdict == 1)
                {
                    r.Error = (ext == "" ? "Files without an extension" : "." + ext + " files") + " aren't supported. In the program that made it, export to STEP, STL or 3MF.";
                    return r;
                }
                // The header check is strict about details like a leading blank line, so let the real reader decide.
                mismatch = verdict == 2;
                if (mismatch) Set("scene.skip_content_check", "true");
                ok = F3D.f3d_scene_add(scene, F3D.Utf8(path)) != 0;
            }
            F3D.SceneInfo info;
            F3D.f3d_scene_get_scene_info(scene, out info);
            if (!ok || info.points == 0)
            {
                r.Error = ok ? "The file opened but contains no 3D geometry." : mismatch
                    ? "The contents don't match a valid ." + ext + " file. It may be damaged or saved with the wrong extension."
                    : "The file is damaged or incomplete. Export or copy it again.";
                F3D.f3d_scene_clear(scene);
                return r;
            }
            if (r.Summary == null) r.Summary = info.cells.ToString("N0") + " faces";
            hasModel = true;
            camera.SetView(flat ? "top" : "iso");
            camera.Fit(view);
        }
        catch (UnauthorizedAccessException) { r.Error = "Windows denied access to this file."; }
        catch (IOException x) { r.Error = x.Message; }
        catch (OutOfMemoryException) { r.Error = "This file needs more memory than is available."; }
        return r;
    }

    // Formats we read ourselves. Null means the engine should do it.
    Geometry ReadOwn(string path, string ext)
    {
        if (Formats.IsGCode(path)) return GCode.Read(File.ReadAllBytes(path));
        try
        {
            if (ext == "3mf") { Geometry g = ThreeMf.Read(path); return g.IsEmpty ? null : g; }
            if (ext == "amf") { Geometry g = Amf.Read(path); return g.IsEmpty ? null : g; }
            if (ext == "dxf") { Geometry g = Dxf.Read(path); flat = g != null && g.TriangleCount == 0; return g; }
        }
        catch (InvalidDataException) { }
        catch (System.Xml.XmlException) { }
        catch (FormatException) { }
        catch (InvalidOperationException) { }
        return null;
    }

    // Uses the file's own colours when it has them, and a neutral material when it doesn't.
    void Look(string path, string ext)
    {
        bool cadColors = Formats.IsCad(path), ifc = ext == "ifc", lines = own != null && own.TriangleCount == 0;
        bool plain = own == null && (ext == "stl" || ext == "off" || ext == "drc" || ext == "dxf");
        bool cloud = Array.IndexOf(Formats.Data, ext) >= 0 || ext == "ply";
        Set("model.coloring", own != null || cadColors || ifc || cloud ? "direct" : "material");
        Set("model.scivis.field", own != null || cadColors || ifc ? "cells" : "any");
        if (ifc) Set("model.scivis.array_name", "Colors"); else if (own != null) Set("model.scivis.array_name", "Colour"); else Unset("model.scivis.array_name");
        if (plain) Set("model.color.rgb", "0.86,0.84,0.79"); else Unset("model.color.rgb");
        if (lines) { Set("model.unlit", "true"); Set("render.line_width", "1.6"); } else { Unset("model.unlit"); Unset("render.line_width"); }
        Set("render.effect.blending.mode", ext == "glb" || ext == "gltf" || ifc ? "ddp" : "none");
    }

    bool SomethingVisible()
    {
        IntPtr image = F3D.f3d_window_render_to_image(window, 0), data = F3D.f3d_image_get_content(image);
        int w = F3D.f3d_image_get_width(image), h = F3D.f3d_image_get_height(image), n = F3D.f3d_image_get_channel_count(image), different = 0;
        var pixels = new byte[w * h * n];
        System.Runtime.InteropServices.Marshal.Copy(data, pixels, 0, pixels.Length);
        F3D.f3d_image_destroy(image);
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        {
            if (x > w * 0.85 && (y < h * 0.2 || y > h * 0.8)) continue;   // the axis marker
            int i = (y * w + x) * n;
            if (Math.Abs(pixels[i] - 111) + Math.Abs(pixels[i + 1] - 126) + Math.Abs(pixels[i + 2] - 141) > 12) different++;
        }
        return different > 200;
    }

    // One transparent picture for File Explorer. Drawn at twice the size, then reduced for smooth edges.
    public static bool Thumb(string path, string png, int size)
    {
        var r = new Renderer();
        r.Create(true);
        r.Set("ui.axis", "false");
        F3D.f3d_window_set_size(r.window, size * 2, size * 2);
        if (r.Load(path).Error != null) return false;
        r.Draw();
        IntPtr image = F3D.f3d_window_render_to_image(r.window, 1);
        F3D.f3d_image_save(image, F3D.Utf8(png), 0);
        F3D.f3d_image_destroy(image);
        using (var s = new MemoryStream(File.ReadAllBytes(png))) using (var picture = System.Drawing.Image.FromStream(s)) Thumbnail.Save(picture, png, size);
        return true;
    }

    // Offscreen self-test used by tests/run-tests.ps1: opens each file, saves a picture, reports the result.
    public static int Check(string outDir, string[] files)
    {
        var r = new Renderer { width = 900, height = 600 };
        r.Create(true);
        F3D.f3d_window_set_size(r.window, 900, 600);
        int failures = 0;
        using (var report = new StreamWriter(Path.Combine(outDir, "results.txt")))
            foreach (string f in files)
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                LoadResult x = r.Load(f);
                r.Draw();
                long ms = clock.ElapsedMilliseconds;
                if (x.Error == null && !r.SomethingVisible()) x.Error = "Loaded, but nothing is visible.";
                if (x.Error != null) failures++;
                else
                {
                    IntPtr image = F3D.f3d_window_render_to_image(r.window, 0);
                    F3D.f3d_image_save(image, F3D.Utf8(Path.Combine(outDir, Path.GetFileName(f) + ".png")), 0);
                    F3D.f3d_image_destroy(image);
                }
                report.WriteLine((x.Error == null ? "OK   " : "FAIL ") + Path.GetFileName(f) + "  " + ms + " ms  " + (x.Error ?? x.Summary));
                report.Flush();
            }
        return failures;
    }
}
