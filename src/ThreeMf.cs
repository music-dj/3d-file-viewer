using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;

// 3MF reader. The engine's own one can't follow meshes stored in separate parts (p:path),
// which is how Bambu Studio, OrcaSlicer and newer PrusaSlicer projects are saved.
class ThreeMf
{
    class Part { public string Path; public int Id; public Matrix Transform; }
    class Mesh
    {
        public readonly List<Vec> Points = new List<Vec>();
        public readonly List<int> Triangles = new List<int>();
        public Dictionary<int, Rgb> TriangleColors;
        public readonly List<Part> Parts = new List<Part>();
        public Rgb? Color;
    }

    readonly Dictionary<string, Mesh> objects = new Dictionary<string, Mesh>(StringComparer.OrdinalIgnoreCase);
    readonly List<Part> build = new List<Part>();
    readonly Dictionary<string, Rgb> slicerColors = new Dictionary<string, Rgb>();
    readonly Geometry result = new Geometry();

    public static Geometry Read(string path)
    {
        var r = new ThreeMf();
        using (var file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        using (var zip = new ZipArchive(file, ZipArchiveMode.Read))
        {
            string root = Root(zip);
            foreach (var e in zip.Entries.Where(e => e.FullName.EndsWith(".model", StringComparison.OrdinalIgnoreCase)))
                using (var s = e.Open()) r.ReadModel(s, Normal(e.FullName), string.Equals(Normal(e.FullName), root, StringComparison.OrdinalIgnoreCase));
            r.ReadSlicerColors(zip);
            foreach (Part p in r.build) r.Emit(p, Matrix.Identity, null, 0);
            if (r.result.IsEmpty)
            {
                // Sliced projects (.gcode.3mf) may carry only the toolpath.
                var code = zip.Entries.FirstOrDefault(e => e.FullName.EndsWith(".gcode", StringComparison.OrdinalIgnoreCase));
                if (code != null)
                    using (var s = code.Open()) using (var m = new MemoryStream()) { s.CopyTo(m); return GCode.Read(m.ToArray()); }
            }
        }
        r.result.Summary = r.result.TriangleCount.ToString("N0") + " faces";
        return r.result;
    }

    static string Normal(string p) { return p.Replace('\\', '/').TrimStart('/'); }

    static string Root(ZipArchive zip) { return Target(zip, "/3dmodel") ?? "3D/3dmodel.model"; }

    // The preview picture the package declares, or null.
    public static byte[] Picture(string path)
    {
        using (var file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        using (var zip = new ZipArchive(file, ZipArchiveMode.Read))
        {
            string name = Target(zip, "/thumbnail");
            var picture = name == null ? null : zip.GetEntry(name);
            if (picture == null) return null;
            using (var s = picture.Open()) using (var m = new MemoryStream()) { s.CopyTo(m); return m.ToArray(); }
        }
    }

    static string Target(ZipArchive zip, string type)
    {
        var rels = zip.GetEntry("_rels/.rels");
        if (rels != null)
            using (var s = rels.Open()) using (var x = XmlReader.Create(s))
                while (x.Read())
                    if (x.LocalName == "Relationship" && (x.GetAttribute("Type") ?? "").EndsWith(type)) return Normal(x.GetAttribute("Target") ?? "");
        return null;
    }

    static double D(string s) { return s == null ? 0 : double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture); }
    static int I(string s, int missing) { int v; return int.TryParse(s, out v) ? v : missing; }

    static Matrix Transform(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return Matrix.Identity;
        double[] v = s.Split(new[] { ' ', '\t', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries).Select(D).ToArray();
        return v.Length == 12 ? new Matrix(v) : Matrix.Identity;
    }

    static string PathOf(XmlReader x, string current)
    {
        string p = x.GetAttribute("path", "http://schemas.microsoft.com/3dmanufacturing/production/2015/06");
        return string.IsNullOrEmpty(p) ? current : Normal(p);
    }

    void ReadModel(Stream stream, string path, bool isRoot)
    {
        var palettes = new Dictionary<int, List<Rgb>>();
        List<Rgb> palette = null;
        Mesh mesh = null;
        int pid = -1, pindex = 0;
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, IgnoreWhitespace = true, IgnoreComments = true };
        using (var x = XmlReader.Create(stream, settings))
            while (x.Read())
            {
                if (x.NodeType != XmlNodeType.Element) continue;
                Rgb c;
                switch (x.LocalName)
                {
                    case "basematerials": case "colorgroup":
                        palettes[I(x.GetAttribute("id"), -1)] = palette = new List<Rgb>();
                        break;
                    case "base": case "color":
                        if (palette != null) { Rgb.TryParse(x.GetAttribute("displaycolor") ?? x.GetAttribute("color"), out c); palette.Add(c); }
                        break;
                    case "object":
                        mesh = new Mesh();
                        pid = I(x.GetAttribute("pid"), -1); pindex = I(x.GetAttribute("pindex"), 0);
                        if (Pick(palettes, pid, pindex, out c)) mesh.Color = c;
                        objects[path + "#" + x.GetAttribute("id")] = mesh;
                        break;
                    case "vertex":
                        if (mesh != null) mesh.Points.Add(new Vec(D(x.GetAttribute("x")), D(x.GetAttribute("y")), D(x.GetAttribute("z"))));
                        break;
                    case "triangle":
                        if (mesh == null) break;
                        string p1 = x.GetAttribute("p1");
                        if (p1 != null && Pick(palettes, I(x.GetAttribute("pid"), pid), I(p1, 0), out c))
                        {
                            if (mesh.TriangleColors == null) mesh.TriangleColors = new Dictionary<int, Rgb>();
                            mesh.TriangleColors[mesh.Triangles.Count / 3] = c;
                        }
                        mesh.Triangles.Add(I(x.GetAttribute("v1"), -1)); mesh.Triangles.Add(I(x.GetAttribute("v2"), -1)); mesh.Triangles.Add(I(x.GetAttribute("v3"), -1));
                        break;
                    case "component":
                        if (mesh != null) mesh.Parts.Add(new Part { Path = PathOf(x, path), Id = I(x.GetAttribute("objectid"), -1), Transform = Transform(x.GetAttribute("transform")) });
                        break;
                    case "item":
                        if (isRoot && x.GetAttribute("printable") != "0")
                            build.Add(new Part { Path = PathOf(x, path), Id = I(x.GetAttribute("objectid"), -1), Transform = Transform(x.GetAttribute("transform")) });
                        break;
                }
            }
    }

    static bool Pick(Dictionary<int, List<Rgb>> palettes, int id, int index, out Rgb c)
    {
        List<Rgb> p;
        if (palettes.TryGetValue(id, out p) && index >= 0 && index < p.Count) { c = p[index]; return true; }
        c = Rgb.Material;
        return false;
    }

    // Bambu Studio and OrcaSlicer keep filament colours beside the model: object and part -> extruder -> colour.
    void ReadSlicerColors(ZipArchive zip)
    {
        var project = zip.GetEntry("Metadata/project_settings.config");
        var model = zip.GetEntry("Metadata/model_settings.config");
        if (project == null || model == null) return;
        var filaments = new List<Rgb>();
        using (var s = new StreamReader(project.Open()))
        {
            Match list = Regex.Match(s.ReadToEnd(), "\"filament_colour\"\\s*:\\s*\\[(.*?)\\]", RegexOptions.Singleline);
            foreach (Match m in Regex.Matches(list.Groups[1].Value, "#[0-9A-Fa-f]{6}")) { Rgb c; Rgb.TryParse(m.Value, out c); filaments.Add(c); }
        }
        string key = null, owner = null;
        using (var s = model.Open()) using (var x = XmlReader.Create(s))
            while (x.Read())
            {
                if (x.NodeType != XmlNodeType.Element) continue;
                if (x.LocalName == "object") key = owner = x.GetAttribute("id");
                else if (x.LocalName == "part") key = owner + "/" + x.GetAttribute("id");
                else if (x.LocalName == "plate") key = null;
                else if (x.LocalName == "metadata" && key != null && x.GetAttribute("key") == "extruder")
                {
                    int n = I(x.GetAttribute("value"), 0);
                    if (n >= 1 && n <= filaments.Count) slicerColors[key] = filaments[n - 1];
                }
            }
    }

    void Emit(Part part, Matrix outer, string owner, int depth)
    {
        Mesh mesh;
        if (depth > 16 || !objects.TryGetValue(part.Path + "#" + part.Id, out mesh)) return;
        Matrix t = part.Transform.Then(outer);
        if (owner == null) owner = part.Id.ToString();
        foreach (Part p in mesh.Parts) Emit(p, t, owner, depth + 1);
        if (mesh.Triangles.Count == 0) return;

        Rgb color, slicer;
        color = mesh.Color ?? Rgb.Material;
        if (slicerColors.TryGetValue(owner + "/" + part.Id, out slicer) || slicerColors.TryGetValue(owner, out slicer)) color = slicer;
        uint first = (uint)result.PointCount;
        foreach (Vec p in mesh.Points) result.Point(t.Apply(p));
        for (int i = 0; i + 2 < mesh.Triangles.Count; i += 3)
        {
            int a = mesh.Triangles[i], b = mesh.Triangles[i + 1], c = mesh.Triangles[i + 2], n = mesh.Points.Count;
            if (a < 0 || b < 0 || c < 0 || a >= n || b >= n || c >= n) continue;
            Rgb own;
            result.Triangle(first + (uint)a, first + (uint)b, first + (uint)c, mesh.TriangleColors != null && mesh.TriangleColors.TryGetValue(i / 3, out own) ? own : color);
        }
    }
}
