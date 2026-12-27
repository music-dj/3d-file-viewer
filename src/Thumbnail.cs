using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

static class Thumbnail
{
    // Fits the picture into a transparent square and saves it as PNG.
    public static void Save(Image picture, string png, int size)
    {
        double k = Math.Min((double)size / picture.Width, (double)size / picture.Height);
        int w = Math.Max(1, (int)(picture.Width * k)), h = Math.Max(1, (int)(picture.Height * k));
        using (var b = new Bitmap(size, size, PixelFormat.Format32bppArgb))
        {
            using (Graphics g = Graphics.FromImage(b))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(picture, (size - w) / 2, (size - h) / 2, w, h);
            }
            b.Save(png, ImageFormat.Png);
        }
    }

    // Slicers save a picture of the project inside the 3MF. It shows painted colours too, and needs no 3D engine.
    public static bool FromPicture(string path, string png, int size)
    {
        if (Formats.Ext(path) != "3mf") return false;
        try
        {
            byte[] data = ThreeMf.Picture(path);
            if (data == null) return false;
            using (var s = new MemoryStream(data)) using (var picture = Image.FromStream(s)) Save(picture, png, size);
            return true;
        }
        catch (InvalidDataException) { return false; }
        catch (System.Xml.XmlException) { return false; }
        catch (ArgumentException) { return false; }   // not a picture
    }
}
