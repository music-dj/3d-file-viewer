using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml;

// AMF reader (plain or zipped). The engine's own one loads these files but draws them invisible.
static class Amf
{
    class Item { public List<Vec> Points = new List<Vec>(); public List<int> Triangles = new List<int>(); }

    public static Geometry Read(string path)
    {
        using (var file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            bool zipped = file.ReadByte() == 'P' && file.ReadByte() == 'K';
            file.Position = 0;
            if (!zipped) return Parse(file);
            using (var zip = new ZipArchive(file, ZipArchiveMode.Read))
            using (var s = zip.Entries.First(e => e.Length > 0).Open()) return Parse(s);
        }
    }

    static Geometry Parse(Stream stream)
    {
        var objects = new Dictionary<string, Item>();
        var places = new List<KeyValuePair<string, double[]>>();   // object id, then x y z rx ry rz
        Item item = null;
        var v = new double[3];
        var t = new int[3];
        string name = "";
        using (var x = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, IgnoreWhitespace = true }))
            while (x.Read())
            {
                if (x.NodeType == XmlNodeType.Element)
                {
                    name = x.LocalName;
                    if (name == "object") objects[x.GetAttribute("id") ?? ""] = item = new Item();
                    else if (name == "constellation") item = null;
                    else if (name == "instance") places.Add(new KeyValuePair<string, double[]>(x.GetAttribute("objectid") ?? "", new double[6]));
                }
                else if (x.NodeType == XmlNodeType.Text)
                {
                    double n;
                    if (!double.TryParse(x.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out n)) continue;
                    int k = Array.IndexOf(new[] { "x", "y", "z", "v1", "v2", "v3", "deltax", "deltay", "deltaz", "rx", "ry", "rz" }, name);
                    if (k >= 0 && k < 3) v[k] = n;
                    else if (k >= 3 && k < 6) t[k - 3] = (int)n;
                    else if (k >= 6 && item == null && places.Count > 0) places[places.Count - 1].Value[k - 6] = n;
                }
                else if (x.NodeType == XmlNodeType.EndElement && item != null)
                {
                    if (x.LocalName == "coordinates") item.Points.Add(new Vec(v[0], v[1], v[2]));
                    else if (x.LocalName == "triangle") item.Triangles.AddRange(t);
                }
            }

        var g = new Geometry();
        if (places.Count == 0) foreach (string id in objects.Keys) places.Add(new KeyValuePair<string, double[]>(id, new double[6]));
        foreach (var p in places)
        {
            if (!objects.TryGetValue(p.Key, out item)) continue;
            Matrix m = Place(p.Value);
            uint first = (uint)g.PointCount;
            int count = item.Points.Count;
            foreach (Vec q in item.Points) g.Point(m.Apply(q));
            for (int i = 0; i + 2 < item.Triangles.Count; i += 3)
            {
                int a = item.Triangles[i], b = item.Triangles[i + 1], c = item.Triangles[i + 2];
                if (a >= 0 && b >= 0 && c >= 0 && a < count && b < count && c < count) g.Triangle(first + (uint)a, first + (uint)b, first + (uint)c, Rgb.Material);
            }
        }
        g.Summary = g.TriangleCount.ToString("N0") + " faces";
        return g;
    }

    static Matrix Place(double[] d)
    {
        double a = d[3] * Math.PI / 180, b = d[4] * Math.PI / 180, c = d[5] * Math.PI / 180;
        return new Matrix(1, 0, 0, 0, Math.Cos(a), Math.Sin(a), 0, -Math.Sin(a), Math.Cos(a), 0, 0, 0)
            .Then(new Matrix(Math.Cos(b), 0, -Math.Sin(b), 0, 1, 0, Math.Sin(b), 0, Math.Cos(b), 0, 0, 0))
            .Then(new Matrix(Math.Cos(c), Math.Sin(c), 0, -Math.Sin(c), Math.Cos(c), 0, 0, 0, 1, d[0], d[1], d[2]));
    }
}
