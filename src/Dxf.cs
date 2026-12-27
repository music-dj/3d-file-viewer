using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

// Text DXF reader for drawings and 3D faces. The engine's own one drops circles, arcs, splines and light polylines.
// Not drawn: text, dimensions, hatches, and ACIS solids (3DSOLID), which DXF stores in a closed format.
class Dxf
{
    struct Pair { public int Code; public string Value; }

    class Entity
    {
        public string Type;
        public readonly List<Pair> Pairs = new List<Pair>();
        public readonly List<Entity> Children = new List<Entity>();   // POLYLINE vertices

        public string S(int code) { foreach (var p in Pairs) if (p.Code == code) return p.Value; return null; }
        public double D(int code, double missing = 0) { string s = S(code); return s == null ? missing : Parse(s); }
        public int I(int code, int missing = 0) { return (int)D(code, missing); }
        public Vec P(int i) { return new Vec(D(10 + i), D(20 + i), D(30 + i)); }
        public List<double> All(int code) { return Pairs.Where(p => p.Code == code).Select(p => Parse(p.Value)).ToList(); }
    }

    const int MaxLines = 20000000;   // stops files whose nested blocks multiply without end
    readonly Dictionary<string, List<Entity>> blocks = new Dictionary<string, List<Entity>>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, Vec> bases = new Dictionary<string, Vec>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, int> layerColors = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
    readonly Geometry g = new Geometry();

    static double Parse(string s) { double v; return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : 0; }

    // Returns null when this is not a text DXF, so the caller can fall back to the engine.
    public static Geometry Read(string path)
    {
        var all = new List<Entity>();
        using (var r = new StreamReader(path))
        {
            string a, b;
            while ((a = r.ReadLine()) != null && (b = r.ReadLine()) != null)
            {
                int code;
                if (!int.TryParse(a.Trim(), out code)) { if (all.Count == 0) return null; break; }
                if (code == 0) all.Add(new Entity { Type = b.Trim().ToUpperInvariant() });
                else if (all.Count > 0) all[all.Count - 1].Pairs.Add(new Pair { Code = code, Value = b.Trim() });
            }
        }
        var d = new Dxf();
        List<Entity> model = d.Sort(all);
        d.Draw(model, Matrix.Identity, 7, 0);
        d.g.Summary = d.g.TriangleCount > 0 ? d.g.TriangleCount.ToString("N0") + " faces" : d.g.LineCount.ToString("N0") + " lines";
        return d.g;
    }

    List<Entity> Sort(List<Entity> all)
    {
        var model = new List<Entity>();
        List<Entity> target = null;
        Entity polyline = null;
        string section = "";
        foreach (Entity e in all)
        {
            switch (e.Type)
            {
                case "SECTION": section = (e.S(2) ?? "").ToUpperInvariant(); target = section == "ENTITIES" ? model : null; continue;
                case "ENDSEC": target = null; polyline = null; continue;
                case "LAYER": if (e.S(2) != null) layerColors[e.S(2)] = e.I(62, 7); continue;
                case "BLOCK":
                    string name = e.S(2) ?? "";
                    blocks[name] = target = new List<Entity>(); bases[name] = e.P(0);
                    continue;
                case "ENDBLK": target = null; continue;
                case "SEQEND": polyline = null; continue;
                case "VERTEX": if (polyline != null) polyline.Children.Add(e); continue;
            }
            if (target == null || e.I(67) == 1) continue;      // 67: paper space
            target.Add(e);
            polyline = e.Type == "POLYLINE" ? e : null;
        }
        return model;
    }

    static readonly Rgb[] Aci = { new Rgb(240, 243, 246), new Rgb(255, 120, 110), new Rgb(255, 225, 110), new Rgb(130, 225, 130),
        new Rgb(120, 225, 235), new Rgb(150, 180, 255), new Rgb(240, 150, 235), new Rgb(240, 243, 246), new Rgb(40, 48, 58), new Rgb(205, 211, 217) };

    void Draw(List<Entity> entities, Matrix t, int blockColor, int depth)
    {
        foreach (Entity e in entities)
        {
            if (g.LineCount > MaxLines) return;
            int aci = e.I(62, 256);
            if (aci == 256 && !layerColors.TryGetValue(e.S(8) ?? "0", out aci)) aci = 7;
            if (aci == 0) aci = blockColor;
            if (aci < 0) continue;                             // layer switched off
            Rgb color = aci < Aci.Length ? Aci[aci] : Aci[7];
            // Mirrored 2D entities store their coordinates in a flipped frame (extrusion 0,0,-1).
            Matrix m = e.D(230, 1) < 0 && e.Type != "LINE" && e.Type != "3DFACE" && e.Type != "SPLINE" && e.Type != "ELLIPSE" ? new Matrix(-1, 0, 0, 0, 1, 0, 0, 0, -1, 0, 0, 0).Then(t) : t;
            switch (e.Type)
            {
                case "LINE": g.Line(m.Apply(e.P(0)), m.Apply(e.P(1)), color); break;
                case "CIRCLE": Arc(e.P(0), e.D(40), 0, 2 * Math.PI, m, color); break;
                case "ARC":
                    double a = e.D(50) * Math.PI / 180, sweep = e.D(51) * Math.PI / 180 - a;
                    while (sweep <= 1e-9) sweep += 2 * Math.PI;
                    Arc(e.P(0), e.D(40), a, sweep, m, color);
                    break;
                case "ELLIPSE": Ellipse(e, m, color); break;
                case "LWPOLYLINE": Light(e, m, color); break;
                case "POLYLINE": Heavy(e, m, color); break;
                case "SPLINE": Spline(e, m, color); break;
                case "3DFACE": Face(m.Apply(e.P(0)), m.Apply(e.P(1)), m.Apply(e.P(2)), m.Apply(e.S(13) == null ? e.P(2) : e.P(3)), color); break;
                case "SOLID": case "TRACE": Face(m.Apply(e.P(0)), m.Apply(e.P(1)), m.Apply(e.S(13) == null ? e.P(2) : e.P(3)), m.Apply(e.P(2)), color); break;
                case "INSERT": Insert(e, m, aci, depth); break;
            }
        }
    }

    void Insert(Entity e, Matrix t, int color, int depth)
    {
        List<Entity> body;
        string name = e.S(2) ?? "";
        if (depth > 12 || !blocks.TryGetValue(name, out body)) return;
        double sx = e.D(41, 1), sy = e.D(42, 1), sz = e.D(43, 1), r = e.D(50) * Math.PI / 180, c = Math.Cos(r), s = Math.Sin(r);
        Vec b = bases[name], p = e.P(0);
        int columns = Math.Max(1, Math.Min(1000, e.I(70, 1))), rows = Math.Max(1, Math.Min(1000, e.I(71, 1)));
        for (int i = 0; i < columns; i++) for (int j = 0; j < rows; j++)
        {
            double ox = i * e.D(44), oy = j * e.D(45);
            var place = new Matrix(1, 0, 0, 0, 1, 0, 0, 0, 1, -b.X, -b.Y, -b.Z)
                .Then(new Matrix(sx * c, sx * s, 0, -sy * s, sy * c, 0, 0, 0, sz, p.X + ox * c - oy * s, p.Y + ox * s + oy * c, p.Z));
            Draw(body, place.Then(t), color, depth + 1);
        }
    }

    void Face(Vec a, Vec b, Vec c, Vec d, Rgb color)
    {
        uint i = g.Point(a), j = g.Point(b), k = g.Point(c);
        g.Triangle(i, j, k, color);
        if ((d - c).Length > 1e-12) g.Triangle(i, k, g.Point(d), color);
    }

    void Arc(Vec center, double radius, double start, double sweep, Matrix t, Rgb color)
    {
        int steps = Math.Max(4, (int)(Math.Abs(sweep) / 0.09) + 1);
        Vec last = new Vec();
        for (int i = 0; i <= steps; i++)
        {
            double a = start + sweep * i / steps;
            Vec p = t.Apply(center + new Vec(radius * Math.Cos(a), radius * Math.Sin(a), 0));
            if (i > 0) g.Line(last, p, color);
            last = p;
        }
    }

    void Ellipse(Entity e, Matrix t, Rgb color)
    {
        Vec c = e.P(0), u = e.P(1);
        double flip = e.D(230, 1) < 0 ? -1 : 1, ratio = e.D(40, 1), a = e.D(41), b = e.D(42, 2 * Math.PI);
        Vec v = new Vec(-u.Y * ratio * flip, u.X * ratio * flip, 0);
        while (b <= a) b += 2 * Math.PI;
        const int steps = 72;
        for (int i = 0; i < steps; i++)
        {
            double p = a + (b - a) * i / steps, q = a + (b - a) * (i + 1) / steps;
            g.Line(t.Apply(c + u * Math.Cos(p) + v * Math.Sin(p)), t.Apply(c + u * Math.Cos(q) + v * Math.Sin(q)), color);
        }
    }

    // A bulge is tan(angle / 4) of the arc that replaces the straight segment.
    void Segment(Vec a, Vec b, double bulge, Matrix t, Rgb color)
    {
        if (Math.Abs(bulge) < 1e-9) { g.Line(t.Apply(a), t.Apply(b), color); return; }
        double dx = b.X - a.X, dy = b.Y - a.Y, k = (1 - bulge * bulge) / (4 * bulge);
        if (dx == 0 && dy == 0) return;
        var c = new Vec((a.X + b.X) / 2 - dy * k, (a.Y + b.Y) / 2 + dx * k, a.Z);
        Arc(c, (new Vec(a.X, a.Y, a.Z) - c).Length, Math.Atan2(a.Y - c.Y, a.X - c.X), 4 * Math.Atan(bulge), t, color);
    }

    void Path(List<Vec> p, List<double> bulge, bool closed, Matrix t, Rgb color)
    {
        for (int i = 0; i + (closed ? 0 : 1) < p.Count; i++) Segment(p[i], p[(i + 1) % p.Count], bulge[i], t, color);
    }

    void Light(Entity e, Matrix t, Rgb color)
    {
        var p = new List<Vec>(); var bulge = new List<double>();
        double z = e.D(38);
        foreach (Pair q in e.Pairs)
            if (q.Code == 10) { p.Add(new Vec(Parse(q.Value), 0, z)); bulge.Add(0); }
            else if (p.Count > 0 && q.Code == 20) p[p.Count - 1] = new Vec(p[p.Count - 1].X, Parse(q.Value), z);
            else if (p.Count > 0 && q.Code == 42) bulge[p.Count - 1] = Parse(q.Value);
        Path(p, bulge, (e.I(70) & 1) != 0, t, color);
    }

    void Heavy(Entity e, Matrix t, Rgb color)
    {
        int flags = e.I(70);
        List<Entity> corners = e.Children.Where(v => (v.I(70) & 128) == 0 || (v.I(70) & 64) != 0).ToList();
        List<Vec> p = corners.Select(v => v.P(0)).ToList();
        if ((flags & 64) != 0)          // polyface mesh: corners, then faces that index them
        {
            uint first = (uint)g.PointCount;
            foreach (Vec v in p) g.Point(t.Apply(v));
            foreach (Entity f in e.Children.Where(v => (v.I(70) & 192) == 128))
            {
                int[] k = new[] { 71, 72, 73, 74 }.Select(c => Math.Abs(f.I(c)) - 1).Where(i => i >= 0 && i < p.Count).ToArray();
                for (int i = 2; i < k.Length; i++) g.Triangle(first + (uint)k[0], first + (uint)k[i - 1], first + (uint)k[i], color);
            }
        }
        else if ((flags & 16) != 0)     // M x N surface grid
        {
            int m = e.I(71), n = e.I(72);
            if (m < 2 || n < 2 || (long)m * n > p.Count) return;
            int mm = (flags & 1) != 0 ? m : m - 1, nn = (flags & 32) != 0 ? n : n - 1;
            for (int i = 0; i < mm; i++) for (int j = 0; j < nn; j++)
            {
                int i2 = (i + 1) % m, j2 = (j + 1) % n;
                Face(t.Apply(p[i * n + j]), t.Apply(p[i2 * n + j]), t.Apply(p[i2 * n + j2]), t.Apply(p[i * n + j2]), color);
            }
        }
        else Path(p, corners.Select(v => (flags & 8) != 0 ? 0 : v.D(42)).ToList(), (flags & 1) != 0, t, color);
    }

    void Spline(Entity e, Matrix t, Rgb color)
    {
        List<double> x = e.All(10), y = e.All(20), z = e.All(30), knots = e.All(40), w = e.All(41);
        int n = Math.Min(x.Count, y.Count), degree = e.I(71, 3);
        if (n <= degree || degree < 1 || knots.Count < n + degree + 1)
        {
            x = e.All(11); y = e.All(21); z = e.All(31);      // only fit points were stored
            for (int i = 1; i < Math.Min(x.Count, y.Count); i++)
                g.Line(t.Apply(new Vec(x[i - 1], y[i - 1], i - 1 < z.Count ? z[i - 1] : 0)), t.Apply(new Vec(x[i], y[i], i < z.Count ? z[i] : 0)), color);
            return;
        }
        int steps = Math.Min(4000, (n - degree) * 12);
        double from = knots[degree], to = knots[n];
        Vec last = new Vec();
        var h = new double[degree + 1][];
        for (int s = 0; s <= steps; s++)
        {
            double u = from + (to - from) * s / steps;
            int k = degree;
            while (k < n - 1 && u >= knots[k + 1]) k++;
            for (int j = 0; j <= degree; j++)
            {
                int i = k - degree + j;
                double q = i < w.Count ? w[i] : 1;
                h[j] = new[] { x[i] * q, y[i] * q, (i < z.Count ? z[i] : 0) * q, q };
            }
            for (int r = 1; r <= degree; r++)
                for (int j = degree; j >= r; j--)
                {
                    int i = k - degree + j;
                    double span = knots[i + degree - r + 1] - knots[i], a = span == 0 ? 0 : (u - knots[i]) / span;
                    for (int c = 0; c < 4; c++) h[j][c] = (1 - a) * h[j - 1][c] + a * h[j][c];
                }
            double[] o = h[degree];
            Vec p = t.Apply(new Vec(o[0] / o[3], o[1] / o[3], o[2] / o[3]));
            if (s > 0) g.Line(last, p, color);
            last = p;
        }
    }
}
