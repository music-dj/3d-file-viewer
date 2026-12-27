using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;

static class App
{
    public const string Name = "3D File Viewer";
    public static string Version { get { return Application.ProductVersion; } }

    [STAThread]
    static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        bool quiet = args.Contains("--quiet") || args.Contains("--thumb");
        string first = args.Length > 0 ? args[0] : "";
        try
        {
            if (first == "--finish-install") { Shell.FinishInstall(); return; }
            if (first == "--register") { Shell.Register(); return; }
            if (first == "--unregister") { Shell.Unregister(); return; }
            if (first == "--uninstall")
            {
                if (!quiet && MessageBox.Show("Remove " + App.Name + " from this account?", App.Name, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
                Shell.Uninstall();
                if (!quiet) MessageBox.Show(App.Name + " was removed.", App.Name);
                return;
            }
            if (first == "--thumb" && Thumbnail.FromPicture(args[1], args[2], int.Parse(args[3]))) return;
            string engine = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "engine");
            if (!File.Exists(Path.Combine(engine, "f3d_c_api.dll"))) throw new Exception("The \"engine\" folder is missing next to the program. Install or extract " + App.Name + " again.");
            Win32.SetDllDirectory(engine);
            if (first == "--check") Win32.QuitNow(Renderer.Check(args[1], args.Skip(2).ToArray()));
            if (first == "--thumb") Win32.QuitNow(Renderer.Thumb(args[1], args[2], int.Parse(args[3])) ? 0 : 1);
        }
        catch (Exception x)
        {
            if (!quiet) MessageBox.Show(x.Message, App.Name, MessageBoxButtons.OK, MessageBoxIcon.Error);
            Environment.ExitCode = 1;
            return;
        }
        Application.Run(new MainForm(first == "" ? null : Path.GetFullPath(first)));
    }
}
