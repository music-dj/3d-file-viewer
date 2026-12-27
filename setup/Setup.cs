using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

// Per-user installer. Copies the program to %LOCALAPPDATA%\Programs, so Windows never asks for an administrator.
static class Setup
{
    const string Name = "3D File Viewer", Exe = "3DFileViewer.exe", List = "installed-files.txt";
    static readonly string Target = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "3DFileViewer");

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Contains("--quiet"))
        {
            try { Install(p => { }); return 0; } catch (Exception) { return 1; }
        }
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new SetupForm(args.Contains("--update")));
        return 0;
    }

    static string Inside(string relative)
    {
        string full = Path.GetFullPath(Path.Combine(Target, relative));
        if (!full.StartsWith(Target + "\\", StringComparison.OrdinalIgnoreCase)) throw new Exception("The installer is damaged. Build or download it again.");
        return full;
    }

    // The viewer may be closing for an update, or drawing a thumbnail, so give it a moment.
    static void WaitUntilClosed(string exe)
    {
        for (int tries = 30; File.Exists(exe); tries--)
            try { using (File.Open(exe, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) return; }
            catch (IOException)
            {
                if (tries == 0) throw new Exception(Name + " is open. Close all its windows, then choose Install again.");
                Thread.Sleep(500);
            }
    }

    // Explorer may still have the thumbnail library loaded. Windows can't overwrite it then, but can move it away.
    static void Remove(string file)
    {
        try { File.Delete(file); }
        catch (UnauthorizedAccessException) { File.Move(file, Path.Combine(Path.GetTempPath(), "3DFileViewer-" + Guid.NewGuid().ToString("N") + ".old")); }
    }

    public static void Install(Action<int> progress)
    {
        string exe = Path.Combine(Target, Exe), list = Path.Combine(Target, List);
        WaitUntilClosed(exe);
        Directory.CreateDirectory(Target);
        string[] old = File.Exists(list) ? File.ReadAllLines(list) : new string[0];
        var files = new List<string>();
        using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"))
        using (var zip = new ZipArchive(s))
        {
            // Record everything first: an interrupted install can still be removed or repaired.
            foreach (var e in zip.Entries) if (e.Name != "") files.Add(e.FullName.Replace('/', '\\'));
            File.WriteAllLines(list, files.Union(old));
            long total = zip.Entries.Sum(e => e.Length), done = 0;
            Remove(exe);   // it comes back last, so Explorer can't start it for a thumbnail halfway through
            foreach (var e in zip.Entries.OrderBy(e => e.Name == Exe))
            {
                if (e.Name == "") continue;
                string to = Inside(e.FullName);
                Directory.CreateDirectory(Path.GetDirectoryName(to));
                Remove(to);
                e.ExtractToFile(to);
                done += e.Length;
                progress((int)(done * 100 / total));
            }
        }
        // Files that an older version had and this one doesn't.
        foreach (string f in old.Except(files, StringComparer.OrdinalIgnoreCase))
            if (f.Length > 0 && File.Exists(Inside(f))) Remove(Inside(f));
        File.WriteAllLines(list, files);
        using (var p = Process.Start(new ProcessStartInfo(exe, "--finish-install --quiet") { UseShellExecute = false }))
        {
            p.WaitForExit();
            if (p.ExitCode != 0) throw new Exception("The files were copied, but Windows didn't accept the \"Open with\" registration.");
        }
    }

    public static void Launch() { Process.Start(Path.Combine(Target, Exe)); }
    public static string Title { get { return Name + " " + Application.ProductVersion; } }
}

class SetupForm : Form
{
    readonly Label title = new Label(), text = new Label();
    readonly ProgressBar progress = new ProgressBar();
    readonly Button go = new Button(), close = new Button();
    bool installed;
    readonly bool updating;

    public SetupForm(bool update)
    {
        AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi;
        Text = "Install " + Setup.Title;
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        ClientSize = new Size(460, 214); FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(246, 248, 249); ForeColor = Color.FromArgb(28, 41, 56);
        Font = new Font("Bahnschrift", 10);
        title.SetBounds(24, 20, 412, 32); title.Font = new Font("Bahnschrift", 16); title.Text = Setup.Title;
        text.SetBounds(24, 58, 412, 62);
        text.Text = "Installs for your account only, no administrator needed, and adds \"Open with\" and thumbnails for 3D files.";
        progress.SetBounds(24, 126, 412, 8); progress.Visible = false;
        go.SetBounds(206, 160, 116, 34); go.Text = "Install"; go.FlatStyle = FlatStyle.Flat; go.FlatAppearance.BorderSize = 0;
        go.BackColor = Color.FromArgb(38, 63, 150); go.ForeColor = Color.White;
        close.SetBounds(330, 160, 106, 34); close.Text = "Cancel"; close.FlatStyle = FlatStyle.Flat; close.FlatAppearance.BorderColor = Color.FromArgb(180, 190, 200);
        go.Click += delegate { if (installed) { Setup.Launch(); Close(); } else Begin(); };
        close.Click += delegate { Close(); };
        updating = update;
        if (update) Shown += delegate { Begin(); };
        AcceptButton = go; CancelButton = close;
        Controls.AddRange(new Control[] { title, text, progress, go, close });
    }

    void Begin()
    {
        go.Enabled = close.Enabled = ControlBox = false; progress.Visible = true;
        text.Text = "Installing...";
        new Thread(() =>
        {
            string error = null;
            try { Setup.Install(p => BeginInvoke((Action)(() => progress.Value = Math.Min(100, p)))); }
            catch (Exception x) { error = x.Message; }
            BeginInvoke((Action)(() => Done(error)));
        }) { IsBackground = true }.Start();
    }

    void Done(string error)
    {
        go.Enabled = close.Enabled = ControlBox = true; progress.Visible = false;
        if (error != null) { text.Text = error; return; }
        installed = true;
        if (updating) { Setup.Launch(); Close(); return; }
        text.Text = "Installed. To make it the default, right-click a 3D file, choose Open with > Choose another app, pick 3D File Viewer and press Always.";
        go.Text = "Open viewer"; close.Text = "Close";
    }
}
