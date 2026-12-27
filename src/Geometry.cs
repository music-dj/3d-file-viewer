using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

struct Rgb
{
    public byte R, G, B;
    public Rgb(int r, int g, int b) { R = (byte)r; G = (byte)g; B = (byte)b; }
    public Rgb Shade(double k) { return new Rgb((int)(R * k), (int)(G * k), (int)(B * k)); }
    public static readonly Rgb Material = new Rgb(219, 214, 201);

    public static bool TryParse(string hex, out Rgb c)
    {
        c = Material;
        int v;
        if (hex == null || hex.Length < 7 || hex[0] != '#') return false;
        if (!int.TryParse(hex.Substring(1, 6), System.Globalization.NumberStyles.HexNumber, null, out v)) return false;
        c = new Rgb(v >> 16 & 255, v >> 8 & 255, v & 255);
        return true;
    }
}

// Affine transform, row-vector convention (the order 3MF writes its twelve numbers in).
class Matrix
{
    readonly double[] m;
    public static readonly Matrix Identity = new Matrix(1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0);
    public Matrix(params double[] values) { m = values; }

    public Vec Apply(Vec p)
    {
        return new Vec(p.X * m[0] + p.Y * m[3] + p.Z * m[6] + m[9], p.X * m[1] + p.Y * m[4] + p.Z * m[7] + m[10], p.X * m[2] + p.Y * m[5] + p.Z * m[8] + m[11]);
    }

    // This transform first, then the outer one.
    public Matrix Then(Matrix o)
    {
        var r = new double[12];
        for (int i = 0; i < 4; i++) for (int j = 0; j < 3; j++)
            r[i * 3 + j] = m[i * 3] * o.m[j] + m[i * 3 + 1] * o.m[3 + j] + m[i * 3 + 2] * o.m[6 + j] + (i == 3 ? o.m[9 + j] : 0);
        return new Matrix(r);
    }
}

// Lines and triangles built by our own readers (G-code, 3MF, DXF), handed to the engine without copying.
class Geometry : IDisposable
{
    readonly List<float> points = new List<float>();
    readonly List<uint> lines = new List<uint>(), triangles = new List<uint>();
    readonly List<byte> lineColors = new List<byte>(), triangleColors = new List<byte>();
    readonly List<GCHandle> pins = new List<GCHandle>();
    readonly List<IntPtr> memory = new List<IntPtr>();
    F3D.GetViewFn getView; F3D.NeedUpdateFn needUpdate; F3D.UpdatedFn updated;   // kept alive for the engine

    public string Summary;
    public int PointCount { get { return points.Count / 3; } }
    public int LineCount { get { return lines.Count / 2; } }
    public int TriangleCount { get { return triangles.Count / 3; } }
    public bool IsEmpty { get { return lines.Count == 0 && triangles.Count == 0; } }

    public uint Point(Vec p)
    {
        points.Add((float)p.X); points.Add((float)p.Y); points.Add((float)p.Z);
        return (uint)(points.Count / 3 - 1);
    }

    static void Add(List<byte> to, Rgb c) { to.Add(c.R); to.Add(c.G); to.Add(c.B); }
    public void Line(Vec a, Vec b, Rgb c) { lines.Add(Point(a)); lines.Add(Point(b)); Add(lineColors, c); }
    public void Triangle(uint a, uint b, uint c, Rgb color) { triangles.Add(a); triangles.Add(b); triangles.Add(c); Add(triangleColors, color); }

    IntPtr Pin(object array) { var h = GCHandle.Alloc(array, GCHandleType.Pinned); pins.Add(h); return h.AddrOfPinnedObject(); }
    IntPtr Copy(object value) { IntPtr p = Marshal.AllocHGlobal(Marshal.SizeOf(value)); memory.Add(p); Marshal.StructureToPtr(value, p, false); return p; }
    IntPtr Text(string s) { IntPtr p = Marshal.StringToHGlobalAnsi(s); memory.Add(p); return p; }

    static F3D.DataArray Data(IntPtr name, int type, IntPtr data, uint components)
    {
        return new F3D.DataArray { name = name, type = type, data = data, components = (UIntPtr)components, stride = (UIntPtr)components };
    }

    F3D.CellArray Cells(List<uint> indices, int size)
    {
        int cells = indices.Count / size;
        var offsets = new uint[cells + 1];
        for (int i = 0; i <= cells; i++) offsets[i] = (uint)(i * size);
        return new F3D.CellArray
        {
            offsetCount = (UIntPtr)(uint)offsets.Length, offsets = Data(IntPtr.Zero, F3D.U32, Pin(offsets), 1),
            indexCount = (UIntPtr)(uint)indices.Count, indices = Data(IntPtr.Zero, F3D.U32, Pin(indices.Count == 0 ? new uint[1] : indices.ToArray()), 1)
        };
    }

    // The engine reads these buffers in place, so this object must live until the scene is cleared.
    public bool AddTo(IntPtr scene)
    {
        lineColors.AddRange(triangleColors);   // cell colours are ordered lines first, then polygons
        var view = new F3D.MemoryView
        {
            pointCount = (UIntPtr)(uint)PointCount,
            points = Data(IntPtr.Zero, F3D.F32, Pin(points.ToArray()), 3),
            vertices = Cells(new List<uint>(), 1),
            lines = Cells(lines, 2),
            polygons = Cells(triangles, 3),
            cellScalars = Copy(Data(Text("Colour"), F3D.U8, Pin(lineColors.ToArray()), 3)),
            cellScalarsCount = (UIntPtr)1u
        };
        foreach (var l in new[] { lines, triangles }) { l.Clear(); l.TrimExcess(); }
        foreach (var l in new[] { lineColors, triangleColors }) { l.Clear(); l.TrimExcess(); }
        points.Clear(); points.TrimExcess();
        IntPtr pView = Copy(view);
        getView = (t, o) => pView; needUpdate = o => 0; updated = o => { };
        var mesh = new F3D.MeshView
        {
            name = Text("model"),
            getMemoryView = Marshal.GetFunctionPointerForDelegate(getView),
            needUpdate = Marshal.GetFunctionPointerForDelegate(needUpdate),
            updated = Marshal.GetFunctionPointerForDelegate(updated)
        };
        return F3D.f3d_scene_add_mesh_view(scene, ref mesh) != 0;
    }

    public void Dispose()
    {
        foreach (var h in pins) h.Free();
        foreach (var p in memory) Marshal.FreeHGlobal(p);
        pins.Clear(); memory.Clear();
    }
}
