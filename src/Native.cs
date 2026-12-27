using System;
using System.Runtime.InteropServices;
using System.Text;

// Thin P/Invoke layer: F3D C API (f3d_c_api.dll) and the few Win32/WGL calls we need.
static class F3D
{
    const string D = "f3d_c_api.dll";
    const CallingConvention C = CallingConvention.Cdecl;

    [StructLayout(LayoutKind.Sequential)]
    public struct CameraState
    {
        public double px, py, pz, fx, fy, fz, ux, uy, uz, angle;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct SceneInfo { public int files, actors; public long points, cells; }

    [StructLayout(LayoutKind.Sequential)]
    public struct DataArray
    {
        public IntPtr name; public int type; public IntPtr data;
        public UIntPtr components, stride; public int timeDependent;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct CellArray
    {
        public UIntPtr offsetCount; public DataArray offsets;
        public UIntPtr indexCount; public DataArray indices;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MemoryView
    {
        public UIntPtr pointCount;
        public DataArray points, normals, texcoords;
        public CellArray vertices, lines, polygons;
        public IntPtr pointScalars; public UIntPtr pointScalarsCount;
        public IntPtr cellScalars; public UIntPtr cellScalarsCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MeshView
    {
        public double timeMin, timeMax; public IntPtr name;
        public IntPtr getMemoryView, needUpdate, updated, opaque;
    }

    public const int U8 = 0, U32 = 4, F32 = 8;

    [UnmanagedFunctionPointer(C)] public delegate void LogFn(int level, IntPtr message);
    [UnmanagedFunctionPointer(C)] public delegate IntPtr GetViewFn(double time, IntPtr opaque);
    [UnmanagedFunctionPointer(C)] public delegate int NeedUpdateFn(IntPtr opaque);
    [UnmanagedFunctionPointer(C)] public delegate void UpdatedFn(IntPtr opaque);

    [DllImport(D, CallingConvention = C)] public static extern void f3d_engine_autoload_plugins();
    [DllImport(D, CallingConvention = C)] public static extern IntPtr f3d_engine_create(int offscreen);
    [DllImport(D, CallingConvention = C)] public static extern IntPtr f3d_engine_create_external_wgl();
    [DllImport(D, CallingConvention = C)] public static extern IntPtr f3d_engine_get_options(IntPtr e);
    [DllImport(D, CallingConvention = C)] public static extern IntPtr f3d_engine_get_window(IntPtr e);
    [DllImport(D, CallingConvention = C)] public static extern IntPtr f3d_engine_get_scene(IntPtr e);
    [DllImport(D, CallingConvention = C)] public static extern int f3d_engine_set_reader_option(byte[] name, byte[] value);
    [DllImport(D, CallingConvention = C)] public static extern IntPtr f3d_window_get_camera(IntPtr w);
    [DllImport(D, CallingConvention = C)] public static extern int f3d_window_render(IntPtr w);
    [DllImport(D, CallingConvention = C)] public static extern IntPtr f3d_window_render_to_image(IntPtr w, int noBackground);
    [DllImport(D, CallingConvention = C)] public static extern void f3d_window_set_size(IntPtr w, int x, int y);
    [DllImport(D, CallingConvention = C)] public static extern void f3d_scene_clear(IntPtr s);
    [DllImport(D, CallingConvention = C)] public static extern int f3d_scene_supports(IntPtr s, byte[] path);
    [DllImport(D, CallingConvention = C)] public static extern int f3d_scene_add(IntPtr s, byte[] path);
    [DllImport(D, CallingConvention = C)] public static extern int f3d_scene_add_mesh_view(IntPtr s, ref MeshView view);
    [DllImport(D, CallingConvention = C)] public static extern int f3d_scene_get_scene_info(IntPtr s, out SceneInfo info);
    [DllImport(D, CallingConvention = C)] public static extern void f3d_camera_set_state(IntPtr c, ref CameraState s);
    [DllImport(D, CallingConvention = C)] public static extern void f3d_camera_get_state(IntPtr c, out CameraState s);
    [DllImport(D, CallingConvention = C)] public static extern void f3d_camera_reset_to_bounds(IntPtr c, double zoom);
    [DllImport(D, CallingConvention = C)] public static extern void f3d_options_set_as_string_representation(IntPtr o, byte[] name, byte[] value);
    [DllImport(D, CallingConvention = C)] public static extern void f3d_options_remove_value(IntPtr o, byte[] name);
    [DllImport(D, CallingConvention = C)] public static extern void f3d_log_forward(LogFn fn);
    [DllImport(D, CallingConvention = C)] public static extern void f3d_log_set_verbose_level(int level, int stdErr);
    [DllImport(D, CallingConvention = C)] public static extern int f3d_image_save(IntPtr image, byte[] path, int format);
    [DllImport(D, CallingConvention = C)] public static extern void f3d_image_destroy(IntPtr image);
    [DllImport(D, CallingConvention = C)] public static extern IntPtr f3d_image_get_content(IntPtr image);
    [DllImport(D, CallingConvention = C)] public static extern int f3d_image_get_width(IntPtr image);
    [DllImport(D, CallingConvention = C)] public static extern int f3d_image_get_height(IntPtr image);
    [DllImport(D, CallingConvention = C)] public static extern int f3d_image_get_channel_count(IntPtr image);

    public static byte[] Utf8(string s) { return Encoding.UTF8.GetBytes(s + "\0"); }
}

static class Win32
{
    [StructLayout(LayoutKind.Sequential)]
    struct PixelFormat
    {
        public short size, version; public int flags;
        public byte type, color, r, rs, g, gs, b, bs, a, @as, acc, ar, ag, ab, aa, depth, stencil, aux, layer, reserved;
        public int layerMask, visibleMask, damageMask;
    }

    [DllImport("kernel32", CharSet = CharSet.Unicode)] public static extern bool SetDllDirectory(string path);
    [DllImport("kernel32")] static extern bool TerminateProcess(IntPtr process, uint code);
    [DllImport("kernel32")] static extern IntPtr GetCurrentProcess();
    [DllImport("user32")] static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("gdi32")] static extern int ChoosePixelFormat(IntPtr dc, ref PixelFormat p);
    [DllImport("gdi32")] static extern bool SetPixelFormat(IntPtr dc, int format, ref PixelFormat p);
    [DllImport("gdi32")] public static extern bool SwapBuffers(IntPtr dc);
    [DllImport("opengl32")] static extern IntPtr wglCreateContext(IntPtr dc);
    [DllImport("opengl32")] static extern bool wglMakeCurrent(IntPtr dc, IntPtr rc);
    [DllImport("user32")] static extern int GetWindowLong(IntPtr hwnd, int index);
    [DllImport("user32")] static extern int SetWindowLong(IntPtr hwnd, int index, int value);
    [DllImport("user32")] static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, int flags);

    // Adds or removes the title bar and border, and moves the window, in one step.
    // Its normal or maximized state is untouched, so going back to the old rectangle restores it exactly.
    public static void SetFrame(IntPtr hwnd, bool framed, System.Drawing.Rectangle r)
    {
        const int style = -16, frame = 0x00CF0000, frameChanged = 0x0020, noOwnerOrder = 0x0200;
        int now = GetWindowLong(hwnd, style);
        SetWindowLong(hwnd, style, framed ? now | frame : now & ~frame);
        SetWindowPos(hwnd, IntPtr.Zero, r.X, r.Y, r.Width, r.Height, frameChanged | noOwnerOrder);
    }

    [DllImport("shell32")] public static extern void SHChangeNotify(int e, int flags, IntPtr a, IntPtr b);

    // Creates an OpenGL context on the window and makes it current on the calling thread.
    public static IntPtr CreateGL(IntPtr hwnd)
    {
        IntPtr dc = GetDC(hwnd);
        var p = new PixelFormat { size = 40, version = 1, flags = 4 | 32 | 1, color = 32, depth = 24, stencil = 8 };
        if (!SetPixelFormat(dc, ChoosePixelFormat(dc, ref p), ref p)) throw new Exception("No OpenGL pixel format is available.");
        IntPtr rc = wglCreateContext(dc);
        if (rc == IntPtr.Zero || !wglMakeCurrent(dc, rc)) throw new Exception("OpenGL could not start on this display.");
        return dc;
    }

    // The engine may be busy inside a long native load, so leave at once instead of waiting for it.
    public static void QuitNow(int code) { TerminateProcess(GetCurrentProcess(), (uint)code); }
}
