using System;
using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

// Per-user Windows integration: "Open with", thumbnails, Default apps, Start menu and uninstall. Writes only to HKCU, so no admin rights.
static class Shell
{
    const string Exe = "3DFileViewer.exe", ProgId = "3DFileViewer.Model", Classes = @"Software\Classes\";
    const string Capabilities = @"Software\3DFileViewer\Capabilities";
    const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\3DFileViewer";
    const string Provider = "{5D0B8B0E-3C0B-4C57-9B0E-6C1F6E2B7A31}", ThumbnailSlot = @"\shellex\{e357fccd-a995-4576-b01f-234630154e96}";
    const string Replaced = @"Software\3DFileViewer\ReplacedThumbnails";   // what each file type used before, so Unregister can put it back
    static string Me { get { return System.Reflection.Assembly.GetExecutingAssembly().Location; } }
    static string StartLink { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), App.Name + ".lnk"); } }

    static void Put(string key, string name, object value) { using (var k = Registry.CurrentUser.CreateSubKey(key)) k.SetValue(name, value); }

    static void Command(string root)
    {
        Put(root + @"\shell\open", "FriendlyAppName", App.Name);
        Put(root + @"\shell\open\command", "", "\"" + Me + "\" \"%1\"");
        Put(root + @"\DefaultIcon", "", "\"" + Me + "\",0");
    }

    static void RegisterThumbnails()
    {
        string dll = Path.Combine(Path.GetDirectoryName(Me), "3DFileViewer.Thumbnails.dll"), server = Classes + @"CLSID\" + Provider + @"\InprocServer32";
        var name = System.Reflection.AssemblyName.GetAssemblyName(dll);
        Put(Classes + @"CLSID\" + Provider, "", App.Name + " thumbnails");
        Put(server, "", "mscoree.dll");
        Put(server, "ThreadingModel", "Both");
        Put(server, "Class", "ThumbnailProvider");
        Put(server, "Assembly", name.FullName);
        Put(server, "RuntimeVersion", "v4.0.30319");
        Put(server, "CodeBase", name.CodeBase);   // not Uri.AbsoluteUri: .NET can't load a percent-encoded Arabic path
        foreach (string e in Formats.All)
        {
            string slot = Classes + "." + e + ThumbnailSlot, before = Get(slot);
            if (before != null && before != Provider) Put(Replaced, e, before);
            Put(slot, "", Provider);
        }
    }

    static void UnregisterThumbnails()
    {
        RegistryKey u = Registry.CurrentUser;
        using (var old = u.OpenSubKey(Replaced))
            foreach (string e in Formats.All)
            {
                string slot = Classes + "." + e + ThumbnailSlot;
                if (Get(slot) != Provider) continue;
                object before = old == null ? null : old.GetValue(e);
                if (before != null) Put(slot, "", before); else u.DeleteSubKeyTree(slot, false);
            }
        u.DeleteSubKeyTree(Replaced, false);
        u.DeleteSubKeyTree(Classes + @"CLSID\" + Provider, false);
    }

    static string Get(string key) { using (var k = Registry.CurrentUser.OpenSubKey(key)) return k == null ? null : k.GetValue("") as string; }

    public static void Register()
    {
        string app = Classes + @"Applications\" + Exe;
        Command(app);
        Put(app, "FriendlyAppName", App.Name);
        Command(Classes + ProgId);
        Put(Classes + ProgId, "", "3D model");
        Put(Capabilities, "ApplicationName", App.Name);
        Put(Capabilities, "ApplicationDescription", "Fast viewer for 3D printing and engineering files");
        foreach (string e in Formats.All)
        {
            Put(app + @"\SupportedTypes", "." + e, "");
            Put(Classes + "." + e + @"\OpenWithProgids", ProgId, "");
            Put(Capabilities + @"\FileAssociations", "." + e, ProgId);
        }
        Put(@"Software\RegisteredApplications", "3DFileViewer", Capabilities);
        RegisterThumbnails();
        Win32.SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
    }

    public static void Unregister()
    {
        UnregisterThumbnails();
        RegistryKey u = Registry.CurrentUser;
        u.DeleteSubKeyTree(Classes + @"Applications\" + Exe, false);
        u.DeleteSubKeyTree(Classes + ProgId, false);
        u.DeleteSubKeyTree(Capabilities, false);
        foreach (string e in Formats.All)
            using (var k = u.OpenSubKey(Classes + "." + e + @"\OpenWithProgids", true)) if (k != null) k.DeleteValue(ProgId, false);
        using (var k = u.OpenSubKey(@"Software\RegisteredApplications", true)) if (k != null) k.DeleteValue("3DFileViewer", false);
        Win32.SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
    }

    public static bool IsInstalled { get { return File.Exists(Path.Combine(Path.GetDirectoryName(Me), "installed-files.txt")); } }

    // Explorer may still have the thumbnail library loaded. Windows can't delete it then, but can move it away.
    static void Remove(string file)
    {
        try { File.Delete(file); }
        catch (UnauthorizedAccessException) { File.Move(file, Path.Combine(Path.GetTempPath(), "3DFileViewer-" + Guid.NewGuid().ToString("N") + ".old")); }
    }

    // Called by the installer after the files are in place.
    public static void FinishInstall()
    {
        Register();
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic link = shell.CreateShortcut(StartLink);
        link.TargetPath = Me;
        link.WorkingDirectory = Path.GetDirectoryName(Me);
        link.Description = "Open 3D printing and engineering files";
        link.Save();
        string dir = Path.GetDirectoryName(Me);
        long size = 0;
        foreach (string f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories)) size += new FileInfo(f).Length;
        Put(UninstallKey, "DisplayName", App.Name);
        Put(UninstallKey, "DisplayVersion", App.Version);
        Put(UninstallKey, "DisplayIcon", Me);
        Put(UninstallKey, "Publisher", App.Name);
        Put(UninstallKey, "InstallLocation", dir);
        Put(UninstallKey, "UninstallString", "\"" + Me + "\" --uninstall");
        Put(UninstallKey, "QuietUninstallString", "\"" + Me + "\" --uninstall --quiet");
        Put(UninstallKey, "EstimatedSize", (int)(size / 1024));
        Put(UninstallKey, "NoModify", 1);
        Put(UninstallKey, "NoRepair", 1);
    }

    // Deletes only the files listed by the installer, then any folders left empty.
    public static void Uninstall()
    {
        string dir = Path.GetDirectoryName(Me), list = Path.Combine(dir, "installed-files.txt");
        if (!File.Exists(list)) throw new Exception("This is a portable copy. Remove it from \"Open with\" in the More menu, then delete its folder.");
        Unregister();
        Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false);
        Registry.CurrentUser.DeleteSubKeyTree(@"Software\3DFileViewer", false);
        if (File.Exists(StartLink)) File.Delete(StartLink);
        foreach (string line in File.ReadAllLines(list))
        {
            string f = Path.GetFullPath(Path.Combine(dir, line));
            if (line.Length > 0 && f.StartsWith(dir + "\\", StringComparison.OrdinalIgnoreCase) && f != Me && File.Exists(f)) Remove(f);
        }
        File.Delete(list);
        string[] folders = Directory.GetDirectories(dir, "*", SearchOption.AllDirectories);
        Array.Sort(folders, (a, b) => b.Length.CompareTo(a.Length));
        foreach (string d in folders) if (Directory.GetFileSystemEntries(d).Length == 0) Directory.Delete(d);
        // The running exe can't delete itself; a hidden shell does it a moment after we exit. rmdir without /s keeps anything else in the folder.
        Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 3 127.0.0.1 >nul & del \"" + Me + "\" & rmdir \"" + dir + "\"")
        { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
    }
}
