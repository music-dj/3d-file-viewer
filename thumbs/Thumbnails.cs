using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

[ComVisible(true), Guid("e357fccd-a995-4576-b01f-234630154e96"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IThumbnailProvider { void GetThumbnail(uint size, out IntPtr bitmap, out int alpha); }

[ComVisible(true), Guid("b824b49d-22ac-4161-ac8a-9916e8fa3f7f"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IInitializeWithStream { void Initialize(IStream stream, uint mode); }

// File Explorer loads this in its own helper process (dllhost) and asks for one picture per file.
// The drawing runs in 3DFileViewer.exe --thumb, so a damaged model can never take Explorer down.
[ComVisible(true), Guid("5D0B8B0E-3C0B-4C57-9B0E-6C1F6E2B7A31"), ClassInterface(ClassInterfaceType.None)]
public class ThumbnailProvider : IThumbnailProvider, IInitializeWithStream
{
    // shortcut: bigger files keep their plain icon, raise it if Explorer should wait longer for them
    const long MaxBytes = 200L << 20;
    const int MaxWait = 20000;
    IStream source;

    public void Initialize(IStream stream, uint mode) { source = stream; }

    public void GetThumbnail(uint size, out IntPtr bitmap, out int alpha)
    {
        string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
        string temp = Path.Combine(Path.GetTempPath(), "3DFileViewer-" + Guid.NewGuid().ToString("N")), model = null, png = temp + ".png";
        try
        {
            model = temp + CopyTo(temp);
            var start = new ProcessStartInfo(Path.Combine(dir, "3DFileViewer.exe"), "--thumb \"" + model + "\" \"" + png + "\" " + size) { UseShellExecute = false, CreateNoWindow = true };
            using (Process p = Process.Start(start))
            {
                if (!p.WaitForExit(MaxWait)) { p.Kill(); p.WaitForExit(); }
                if (p.ExitCode != 0) throw new COMException("No thumbnail for this file.", unchecked((int)0x80004005));
            }
            using (var picture = new Bitmap(png)) bitmap = picture.GetHbitmap(Color.FromArgb(0));
            alpha = 2;   // WTSAT_ARGB
        }
        finally
        {
            if (model != null) File.Delete(model);
            File.Delete(png);
            Marshal.ReleaseComObject(source);   // otherwise the file stays locked until the next garbage collection
        }
    }

    // Returns the extension, which the stream knows from the file's name.
    string CopyTo(string temp)
    {
        System.Runtime.InteropServices.ComTypes.STATSTG info;
        source.Stat(out info, 0);
        if (info.cbSize > MaxBytes) throw new COMException("Too large for a thumbnail.", unchecked((int)0x80004005));
        string ext = Path.GetExtension(info.pwcsName);
        IntPtr read = Marshal.AllocHGlobal(4);
        try
        {
            using (var file = File.Create(temp + ext))
            {
                var buffer = new byte[1 << 20];
                for (int n; ; file.Write(buffer, 0, n))
                {
                    source.Read(buffer, buffer.Length, read);
                    n = Marshal.ReadInt32(read);
                    if (n == 0) return ext;
                }
            }
        }
        catch { File.Delete(temp + ext); throw; }
        finally { Marshal.FreeHGlobal(read); }
    }
}
