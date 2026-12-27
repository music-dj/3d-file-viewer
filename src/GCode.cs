using System;
using System.Collections.Generic;

// Reads G-code toolpaths into coloured line segments.
// Printer files show extrusion only. Files without an E axis (CNC) show the cutting moves.
class GCode
{
    readonly Geometry g = new Geometry();
    readonly HashSet<int> layers = new HashSet<int>();

    static readonly Rgb Outer = new Rgb(226, 142, 60), Inner = new Rgb(232, 196, 92), Infill = new Rgb(176, 74, 62),
        Solid = new Rgb(148, 124, 210), Support = new Rgb(84, 160, 112), Skirt = new Rgb(70, 150, 170), Plain = new Rgb(224, 180, 110);

    static Rgb ColorOf(string type)
    {
        type = type.ToLowerInvariant();
        if (type.Contains("support")) return Support;
        if (type.Contains("skirt") || type.Contains("brim")) return Skirt;
        if (type.Contains("solid") || type.Contains("skin") || type.Contains("surface") || type.Contains("top") || type.Contains("bottom")) return Solid;
        if (type.Contains("infill") || type.Contains("fill")) return Infill;
        if (type.Contains("outer") || type.Contains("external") || type.Contains("overhang")) return Outer;
        if (type.Contains("wall") || type.Contains("perimeter")) return Inner;
        return Plain;
    }

    public static Geometry Read(byte[] d)
    {
        var r = new GCode();
        r.Parse(d, false);
        if (r.g.IsEmpty) r.Parse(d, true);
        r.g.Summary = r.layers.Count.ToString("N0") + (r.layers.Count == 1 ? " layer" : " layers");
        return r.g;
    }

    void Parse(byte[] d, bool cnc)
    {
        double x = 0, y = 0, z = 0, e = 0, unit = 1;
        bool absolute = true, absoluteE = true, ownE = false;   // an explicit M82/M83 outranks G90/G91 for the extruder
        int motion = -1, i = 0, n = d.Length;
        Rgb color = Plain;
        var v = new double[26];
        while (i < n)
        {
            int seen = 0, set = 0, m = -1;
            bool planeOrDwell = false;
            while (i < n && d[i] != '\n')
            {
                int c = d[i];
                if (c == ';')
                {
                    int s = ++i;
                    while (i < n && d[i] != '\n') i++;
                    string note = i - s < 80 ? System.Text.Encoding.ASCII.GetString(d, s, i - s).Trim() : "";
                    if (note.StartsWith("TYPE:")) color = ColorOf(note.Substring(5));
                    else if (note.StartsWith("FEATURE:")) color = ColorOf(note.Substring(8));
                    break;
                }
                if (c == '(') { while (i < n && d[i] != ')' && d[i] != '\n') i++; if (i < n && d[i] == ')') i++; continue; }
                if (c >= 'a' && c <= 'z') c -= 32;
                i++;
                if (c < 'A' || c > 'Z') continue;
                double value;
                if (!Number(d, ref i, out value)) continue;
                if (c == 'G')
                {
                    int code = (int)value;
                    if (value != code) { if (code == 92) planeOrDwell = true; continue; }
                    if (code <= 3) motion = code;
                    else if (code == 20) unit = 25.4;
                    else if (code == 21) unit = 1;
                    else if (code == 90) { absolute = true; if (!ownE) absoluteE = true; }
                    else if (code == 91) { absolute = false; if (!ownE) absoluteE = false; }
                    else if (code == 92) set = 92;
                    else if (code == 4 || code == 10 || code == 28 || code == 29) planeOrDwell = true;
                }
                else if (c == 'M') { m = (int)value; if (m == 82 || m == 83) { ownE = true; absoluteE = m == 82; } }
                else { v[c - 'A'] = value; seen |= 1 << (c - 'A'); }
            }
            i++;
            const int X = 1 << 23, Y = 1 << 24, Z = 1 << 25, E = 1 << 4, I = 1 << 8, J = 1 << 9, R = 1 << 17;
            if (set == 92)
            {
                if ((seen & X) != 0) x = v[23] * unit;
                if ((seen & Y) != 0) y = v[24] * unit;
                if ((seen & Z) != 0) z = v[25] * unit;
                if ((seen & E) != 0) e = v[4] * unit;
                continue;
            }
            if (planeOrDwell || motion < 0 || m >= 0 || (seen & (X | Y | Z | E | I | J)) == 0) continue;

            double nx = (seen & X) != 0 ? (absolute ? 0 : x) + v[23] * unit : x;
            double ny = (seen & Y) != 0 ? (absolute ? 0 : y) + v[24] * unit : y;
            double nz = (seen & Z) != 0 ? (absolute ? 0 : z) + v[25] * unit : z;
            double de = 0;
            if ((seen & E) != 0) { double ne = (absoluteE ? 0 : e) + v[4] * unit; de = ne - e; e = ne; }

            bool draw = cnc ? motion > 0 : de > 0;
            if (draw && (nx != x || ny != y || (cnc && nz != z)))
            {
                if (motion >= 2) Arc(x, y, z, nx, ny, nz, (seen & I) != 0 ? v[8] * unit : 0, (seen & J) != 0 ? v[9] * unit : 0, (seen & R) != 0 ? v[17] * unit : 0, motion == 2, color);
                else Line(x, y, z, nx, ny, nz, color);
                layers.Add((int)Math.Round(nz * 1000));
            }
            else if (draw && motion >= 2 && (seen & (I | J)) != 0)
                Arc(x, y, z, nx, ny, nz, (seen & I) != 0 ? v[8] * unit : 0, (seen & J) != 0 ? v[9] * unit : 0, 0, motion == 2, color);
            x = nx; y = ny; z = nz;
        }
    }

    static bool Number(byte[] d, ref int i, out double value)
    {
        int n = d.Length;
        while (i < n && d[i] == ' ') i++;
        bool negative = false, any = false;
        if (i < n && (d[i] == '-' || d[i] == '+')) { negative = d[i] == '-'; i++; }
        double r = 0, scale = 1;
        while (i < n && d[i] >= '0' && d[i] <= '9') { r = r * 10 + (d[i++] - '0'); any = true; }
        if (i < n && d[i] == '.')
        {
            i++;
            while (i < n && d[i] >= '0' && d[i] <= '9') { r = r * 10 + (d[i++] - '0'); scale *= 10; any = true; }
        }
        value = (negative ? -r : r) / scale;
        return any;
    }

    void Arc(double x, double y, double z, double nx, double ny, double nz, double ci, double cj, double r, bool clockwise, Rgb color)
    {
        if (r != 0)
        {
            double dx = nx - x, dy = ny - y, q = Math.Sqrt(dx * dx + dy * dy);
            if (q == 0) return;
            double h = Math.Sqrt(Math.Max(0, r * r - q * q / 4));
            if (clockwise == (r > 0)) h = -h;
            ci = dx / 2 - dy / q * h; cj = dy / 2 + dx / q * h;
        }
        double cx = x + ci, cy = y + cj, radius = Math.Sqrt(ci * ci + cj * cj);
        if (radius == 0) { Line(x, y, z, nx, ny, nz, color); return; }
        double a = Math.Atan2(y - cy, x - cx), sweep = Math.Atan2(ny - cy, nx - cx) - a;
        if (clockwise) { if (sweep >= -1e-9) sweep -= 2 * Math.PI; } else if (sweep <= 1e-9) sweep += 2 * Math.PI;
        int steps = Math.Max(2, Math.Min(180, (int)(Math.Abs(sweep) / 0.12) + 1));
        double px = x, py = y, pz = z;
        for (int s = 1; s <= steps; s++)
        {
            double t = (double)s / steps, b = a + sweep * t;
            double qx = s == steps ? nx : cx + radius * Math.Cos(b), qy = s == steps ? ny : cy + radius * Math.Sin(b), qz = z + (nz - z) * t;
            Line(px, py, pz, qx, qy, qz, color);
            px = qx; py = qy; pz = qz;
        }
    }

    void Line(double x, double y, double z, double nx, double ny, double nz, Rgb color)
    {
        // Lines have no surface to light, so brightness follows direction. That is what makes walls readable.
        double dx = nx - x, dy = ny - y, len = Math.Sqrt(dx * dx + dy * dy);
        g.Line(new Vec(x, y, z), new Vec(nx, ny, nz), color.Shade(len == 0 ? 0.8 : 0.62 + 0.38 * Math.Abs(dx * 0.8 + dy * 0.6) / len));
    }
}
