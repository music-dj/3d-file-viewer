using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

static class Theme
{
    public static readonly Color Viewport = Color.FromArgb(111, 126, 141);  // must match render.background.color
    public static readonly Color Bar = Color.FromArgb(236, 239, 242);
    public static readonly Color Ink = Color.FromArgb(28, 41, 56);
    public static readonly Color Quiet = Color.FromArgb(84, 98, 113);
    public static readonly Color Hover = Color.FromArgb(214, 221, 228);
    public static readonly Color Active = Color.FromArgb(38, 63, 150);      // layout-dye blue, as used on marked-out metal
    public static readonly Color Paper = Color.FromArgb(246, 248, 249);
    public static Font Font(float size) { return new Font("Bahnschrift", size, FontStyle.Regular, GraphicsUnit.Point); }
}

class BarRenderer : ToolStripProfessionalRenderer
{
    public BarRenderer() { RoundedEdges = false; }
    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { e.Graphics.Clear(e.ToolStrip is ToolStripDropDown ? Theme.Paper : Theme.Bar); }
    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        if (!(e.ToolStrip is ToolStripDropDown)) return;
        using (var p = new Pen(Theme.Hover)) e.Graphics.DrawRectangle(p, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
    }
    protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }
    protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs e) { Back(e); }
    protected override void OnRenderDropDownButtonBackground(ToolStripItemRenderEventArgs e) { Back(e); }
    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e) { Back(e); }
    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        using (var p = new Pen(Color.FromArgb(200, 208, 216)))
            if (e.Vertical) e.Graphics.DrawLine(p, e.Item.Width / 2, 10, e.Item.Width / 2, e.Item.Height - 10);
            else e.Graphics.DrawLine(p, 8, e.Item.Height / 2, e.Item.Width - 8, e.Item.Height / 2);
    }
    static bool On(ToolStripItem i) { var b = i as ToolStripButton; return b != null && b.Checked; }
    static void Back(ToolStripItemRenderEventArgs e)
    {
        if (!On(e.Item) && !(e.Item.Selected && e.Item.Enabled) && !e.Item.Pressed) return;
        using (var b = new SolidBrush(On(e.Item) ? Theme.Active : Theme.Hover)) e.Graphics.FillRectangle(b, 1, 3, e.Item.Width - 2, e.Item.Height - 6);
    }
    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = On(e.Item) ? Color.White : e.Item.Enabled ? e.Item.ForeColor : Color.FromArgb(150, 160, 170);
        base.OnRenderItemText(e);
    }
}

// The window surface the engine draws into.
class Surface : Control
{
    public Action Repaint;
    public bool Ready;
    public Surface()
    {
        SetStyle(ControlStyles.Opaque | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Selectable, true);
        TabStop = true;
    }
    protected override CreateParams CreateParams { get { var c = base.CreateParams; c.ClassStyle |= 0x20; return c; } } // CS_OWNDC
    protected override void OnPaint(PaintEventArgs e) { if (Ready) Repaint(); else e.Graphics.Clear(Theme.Viewport); }
    protected override bool IsInputKey(Keys k) { return (k & Keys.KeyCode) != Keys.Tab; }
}

// Shown when there is no model: start, loading and error states.
class Sheet : Control
{
    public string Title = "", Detail = "";
    public bool ShowSymbol = true;
    public Sheet() { DoubleBuffered = true; ResizeRedraw = true; BackColor = Theme.Viewport; }

    public void Set(string title, string detail, bool symbol) { Title = title; Detail = detail; ShowSymbol = symbol; AccessibleName = title + " " + detail; Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        float s = g.DpiX / 96f, cx = Width / 2f, cy = Height / 2f - 90 * s;
        if (ShowSymbol) Symbol(g, cx, cy - 10 * s, s);
        using (var title = Theme.Font(20)) using (var text = Theme.Font(11))
        using (var center = new StringFormat { Alignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter })
        using (var soft = new SolidBrush(Color.FromArgb(232, 237, 242)))
        {
            float w = Math.Min(Width - 40 * s, 620 * s);
            g.DrawString(Title, title, Brushes.White, new RectangleF(cx - w / 2, cy + 62 * s, w, 38 * s), center);
            g.DrawString(Detail, text, soft, new RectangleF(cx - w / 2, cy + 106 * s, w, 90 * s), center);
        }
    }

    // First-angle projection mark: the truncated cone printed in the corner of engineering drawings.
    static void Symbol(Graphics g, float cx, float cy, float s)
    {
        using (var line = new Pen(Color.White, 2 * s) { LineJoin = LineJoin.Round })
        using (var axis = new Pen(Color.FromArgb(150, 255, 255, 255), 1 * s) { DashPattern = new float[] { 12, 4, 2, 4 } })
        {
            float a = cx - 52 * s, b = cx + 46 * s, R = 30 * s, r = 15 * s;
            g.DrawPolygon(line, new[] { new PointF(a - 32 * s, cy - r), new PointF(a + 32 * s, cy - R), new PointF(a + 32 * s, cy + R), new PointF(a - 32 * s, cy + r) });
            g.DrawEllipse(line, b - R, cy - R, 2 * R, 2 * R);
            g.DrawEllipse(line, b - r, cy - r, 2 * r, 2 * r);
            g.DrawLine(axis, a - 44 * s, cy, b + 42 * s, cy);
            g.DrawLine(axis, b, cy - 42 * s, b, cy + 42 * s);
        }
    }
}

class MainForm : Form
{
    const string Settings = @"Software\3DFileViewer";
    readonly Renderer renderer = new Renderer();
    readonly Surface surface = new Surface { Dock = DockStyle.Fill, AccessibleName = "3D model" };
    readonly Sheet sheet = new Sheet { Dock = DockStyle.Fill };
    readonly ToolStrip bar = new ToolStrip { Dock = DockStyle.Top, GripStyle = ToolStripGripStyle.Hidden, AutoSize = false, Renderer = new BarRenderer(), CanOverflow = true, TabStop = true };
    readonly List<ToolStripItem> needModel = new List<ToolStripItem>();
    readonly Timer slowLoad = new Timer { Interval = 350 }, settled = new Timer { Interval = 150 };
    ToolStripButton edges, grid, update;
    ToolStripLabel status;
    string current;
    bool loading, hasModel, fullScreen, changingMode;
    Rectangle before;
    Point last, pressed;
    MouseButtons drag;

    public MainForm(string file)
    {
        Text = App.Name + " " + App.Version;
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = Theme.Viewport; ForeColor = Theme.Ink; Font = Theme.Font(10);
        AllowDrop = true; KeyPreview = true; MinimumSize = new Size(480, 340);
        RestoreBounds_();
        BuildBar();
        Controls.Add(sheet); Controls.Add(surface); Controls.Add(bar);
        surface.Visible = true;

        surface.Repaint = renderer.Redraw;
        surface.Resize += delegate { SendSize(); settled.Stop(); settled.Start(); };
        settled.Tick += delegate { settled.Stop(); SendSize(); };   // Windows animates maximize and restore; draw once more when it is done
        surface.MouseDown += Down; surface.MouseMove += Move_; surface.MouseUp += Up;
        surface.MouseDoubleClick += (s, e) => { if (e.Button == MouseButtons.Left) renderer.Fit(); };
        MouseWheel += (s, e) => { if (!hasModel) return; Point p = surface.PointToClient(Cursor.Position); renderer.Zoom(e.Delta / 120.0, p.X, p.Y); };
        renderer.Loaded += r => BeginInvoke((Action)(() => OnLoaded(r)));
        renderer.Failed += m => BeginInvoke((Action)(() => { loading = false; slowLoad.Stop(); ShowSheet("The viewer couldn't start", m, false); }));
        slowLoad.Tick += delegate { slowLoad.Stop(); if (loading) ShowSheet("Opening " + Path.GetFileName(current), "Large CAD files can take a while to convert.", false); };
        DragEnter += (s, e) => e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        DragDrop += (s, e) => { var f = e.Data.GetData(DataFormats.FileDrop) as string[]; if (f != null && f.Length > 0) { Activate(); Open(f[0]); } };
        FormClosing += delegate { Hide(); SaveBounds(); Win32.QuitNow(0); };

        ShowStart();
        if (file != null) { sheet.Visible = false; Open(file); }
        Shown += delegate { renderer.Start(surface.Handle, surface.Width, surface.Height); surface.Focus(); CheckForUpdate(); };
    }

    void BuildBar()
    {
        bar.Height = 40; bar.Padding = new Padding(6, 0, 6, 0); bar.Font = Theme.Font(10.5f); bar.ForeColor = Theme.Ink;
        Button("Open", "Open a file (Ctrl+O)", Browse, false);
        bar.Items.Add(new ToolStripSeparator());
        Button("Fit", "Fit the model to the window (F, or double-click)", renderer.Fit, true);
        Button("Iso", "Angled view (0)", () => renderer.View("iso"), true);
        Button("Front", "Front view (1). Back: Ctrl+1", () => renderer.View("front"), true);
        Button("Right", "Right view (3). Left: Ctrl+3", () => renderer.View("right"), true);
        Button("Top", "Top view (7). Bottom: Ctrl+7", () => renderer.View("top"), true);
        bar.Items.Add(new ToolStripSeparator());
        edges = Button("Edges", "Show mesh edges (E)", () => Toggle(edges), true);
        grid = Button("Grid", "Show the ground grid (G)", () => Toggle(grid), true);

        var more = new ToolStripDropDownButton("More") { ShowDropDownArrow = false, Padding = new Padding(8, 0, 8, 0), AutoToolTip = false, Alignment = ToolStripItemAlignment.Right };
        AddMenu(more, "Previous file in folder", "Left", () => Step(-1), true);
        AddMenu(more, "Next file in folder", "Right", () => Step(1), true);
        AddMenu(more, "Reload", "F5", Reload, true);
        AddMenu(more, "Show in folder", "", () => Process.Start("explorer.exe", "/select,\"" + current + "\""), true);
        more.DropDownItems.Add(new ToolStripSeparator());
        AddMenu(more, "Swap up axis (Y and Z)", "U", renderer.FlipUp, true);
        AddMenu(more, "Full screen", "F11", ToggleFullScreen, false);
        more.DropDownItems.Add(new ToolStripSeparator());
        AddMenu(more, "Add to \"Open with\" and thumbnails", "", () => { Shell.Register(); Say("Added. File Explorer now shows thumbnails for 3D files, and Open with > " + App.Name + " opens them."); }, false);
        AddMenu(more, "Remove from \"Open with\" and thumbnails", "", () => { Shell.Unregister(); Say("Removed from \"Open with\" and thumbnails."); }, false);
        AddMenu(more, "Controls and version", "F1", Help, false);
        bar.Items.Add(more);
        update = new ToolStripButton { Alignment = ToolStripItemAlignment.Right, Checked = true, Visible = false, Padding = new Padding(8, 0, 8, 0), DisplayStyle = ToolStripItemDisplayStyle.Text, Overflow = ToolStripItemOverflow.Never };
        bar.Items.Add(update);
        status = new ToolStripLabel("") { Alignment = ToolStripItemAlignment.Right, ForeColor = Theme.Quiet, Overflow = ToolStripItemOverflow.Never, Padding = new Padding(0, 0, 8, 0) };
        bar.Items.Add(status);
    }

    ToolStripButton Button(string text, string tip, Action run, bool model)
    {
        var b = new ToolStripButton(text) { ToolTipText = tip, Padding = new Padding(8, 0, 8, 0), DisplayStyle = ToolStripItemDisplayStyle.Text, Enabled = !model };
        b.Click += delegate { run(); surface.Focus(); };
        bar.Items.Add(b);
        if (model) needModel.Add(b);
        return b;
    }

    void AddMenu(ToolStripDropDownButton owner, string text, string key, Action run, bool model)
    {
        var m = new ToolStripMenuItem(text) { ShortcutKeyDisplayString = key, Enabled = !model, Padding = new Padding(0, 3, 0, 3), ForeColor = Theme.Ink };
        m.Click += delegate { run(); surface.Focus(); };
        owner.DropDownItems.Add(m);
        if (model) needModel.Add(m);
    }

    void Say(string message) { MessageBox.Show(this, message, App.Name); }

    void Help()
    {
        Say(App.Name + " " + App.Version + "\n\n" +
            "Rotate\tdrag with the left button\n" +
            "Pan\tdrag with the middle or right button, or Shift + left\n" +
            "Zoom\tmouse wheel, towards the cursor\n" +
            "Fit\tdouble-click, or F\n" +
            "Views\t0 angled, 1 front, 3 right, 7 top (Ctrl for the opposite side)\n" +
            "Files\tLeft and Right arrows step through the folder\n\n" +
            "3D engine: F3D 4.0.1 (BSD-3-Clause), f3d.app");
    }

    // Once per start, in the background. Offline or blocked: say nothing, the viewer works without it.
    async void CheckForUpdate()
    {
        Release r;
        try { r = await Task.Run(() => Updater.Newer(App.Version)); }
        catch (Exception) { return; }
        if (r == null) return;
        update.Text = "Update to " + r.Version;
        update.ToolTipText = "A new version is available. You have " + App.Version + ".";
        update.Click += delegate { Install(r); };
        update.Visible = true;
    }

    async void Install(Release r)
    {
        if (!Shell.IsInstalled) { Process.Start(Updater.Page); return; }   // a portable copy is replaced by hand
        if (MessageBox.Show(this, "Install version " + r.Version + " now?\n\nYou have " + App.Version + ". The viewer closes, updates and opens again.", App.Name, MessageBoxButtons.OKCancel, MessageBoxIcon.Information) != DialogResult.OK) return;
        update.Enabled = false;
        try
        {
            string setup = await Updater.Download(r, p => update.Text = "Downloading " + p + "%");
            Process.Start(new ProcessStartInfo(setup, "--update") { UseShellExecute = false });
            Close();
        }
        catch (Exception x)
        {
            update.Enabled = true; update.Text = "Update to " + r.Version;
            Say("The update didn't install. " + x.Message);
        }
    }

    void Toggle(ToolStripButton b) { b.Checked = !b.Checked; renderer.Style(edges.Checked, grid.Checked); }

    void ShowSheet(string title, string detail, bool symbol) { sheet.Set(title, detail, symbol); sheet.Visible = true; sheet.BringToFront(); bar.SendToBack(); }
    void ShowStart() { ShowSheet("Drop a 3D file here", "Or press Ctrl+O to choose one.\nSTL, 3MF, OBJ, STEP, IGES, G-code and " + (Formats.All.Length - 6) + " more file types.", true); }

    void EnableModel(bool on) { hasModel = on; foreach (var i in needModel) i.Enabled = on; }

    void Browse()
    {
        using (var d = new OpenFileDialog { Filter = Formats.DialogFilter, Title = "Open a 3D file" })
        {
            if (current != null) d.InitialDirectory = Path.GetDirectoryName(current);
            if (d.ShowDialog(this) == DialogResult.OK) Open(d.FileName);
        }
    }

    void Open(string path)
    {
        if (Directory.Exists(path))
        {
            string first = Directory.GetFiles(path).Where(Formats.IsKnown).OrderBy(f => f, NaturalOrder.Instance).FirstOrDefault();
            if (first == null) { Say("There are no 3D files in that folder."); return; }
            path = first;
        }
        current = path; loading = true;
        Text = Path.GetFileName(path) + " - " + App.Name + " " + App.Version;
        status.Text = "Opening...";
        slowLoad.Stop(); slowLoad.Start();
        renderer.Open(path);
    }

    void Reload() { if (current != null) Open(current); }

    void OnLoaded(LoadResult r)
    {
        if (r.Path != current) return;   // a newer file was requested meanwhile
        loading = false; slowLoad.Stop(); surface.Ready = true;
        bool ok = r.Error == null;
        EnableModel(ok);
        foreach (ToolStripItem i in needModel) if (i is ToolStripMenuItem && !i.Text.StartsWith("Swap")) i.Enabled = true;
        status.Text = ok ? r.Summary : "";
        status.ToolTipText = ok ? "Opened in " + r.Seconds.ToString("0.00") + " s" : "";
        if (ok) { sheet.Visible = false; renderer.Redraw(); }
        else ShowSheet("Couldn't open " + Path.GetFileName(r.Path), r.Error, false);
        surface.Focus();
    }

    void Step(int by)
    {
        if (current == null || loading) return;
        string dir = Path.GetDirectoryName(current);
        if (!Directory.Exists(dir)) return;
        List<string> files = Directory.GetFiles(dir).Where(Formats.IsKnown).OrderBy(f => f, NaturalOrder.Instance).ToList();
        if (files.Count == 0) return;
        int i = files.FindIndex(f => string.Equals(f, current, StringComparison.OrdinalIgnoreCase));
        string next = files[((i < 0 ? 0 : i + by) + files.Count) % files.Count];
        if (next != current) Open(next);
    }

    void Down(object s, MouseEventArgs e)
    {
        surface.Focus();
        if (drag != MouseButtons.None || !hasModel) return;
        drag = e.Button; last = pressed = e.Location;
    }

    void Move_(object s, MouseEventArgs e)
    {
        if (drag == MouseButtons.None || e.Location == last) return;
        int dx = e.X - last.X, dy = e.Y - last.Y;
        last = e.Location;
        bool pan = drag != MouseButtons.Left || (ModifierKeys & Keys.Shift) != 0;
        surface.Cursor = pan ? Cursors.SizeAll : Cursors.Default;
        if (pan) renderer.Pan(dx, dy); else renderer.Rotate(dx, dy);
    }

    void Up(object s, MouseEventArgs e) { if (e.Button == drag) { drag = MouseButtons.None; surface.Cursor = Cursors.Default; } }

    void SendSize() { if (!changingMode && surface.Width > 0 && surface.Height > 0) renderer.Resize(surface.Width, surface.Height); }

    void ToggleFullScreen()
    {
        changingMode = true;      // the engine gets the final size only, not each step on the way
        fullScreen = !fullScreen;
        bar.Visible = !fullScreen;
        if (fullScreen)
        {
            // One extra row: a window that matches the screen exactly is switched to exclusive mode by the graphics driver, which breaks the way back.
            Rectangle screen = Screen.FromControl(this).Bounds;
            before = Bounds;
            Win32.SetFrame(Handle, false, new Rectangle(screen.X, screen.Y, screen.Width, screen.Height + 1));
        }
        else Win32.SetFrame(Handle, true, before);
        changingMode = false;
        SendSize();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys k)
    {
        if (bar.ContainsFocus) return base.ProcessCmdKey(ref msg, k);
        switch (k)
        {
            case Keys.Control | Keys.O: Browse(); return true;
            case Keys.F11: ToggleFullScreen(); return true;
            case Keys.Escape: if (fullScreen) ToggleFullScreen(); return true;
            case Keys.F1: Help(); return true;
            case Keys.F5: Reload(); return true;
            case Keys.Left: case Keys.PageUp: Step(-1); return true;
            case Keys.Right: case Keys.PageDown: Step(1); return true;
        }
        if (hasModel)
            switch (k)
            {
                case Keys.F: renderer.Fit(); return true;
                case Keys.E: Toggle(edges); return true;
                case Keys.G: Toggle(grid); return true;
                case Keys.U: renderer.FlipUp(); return true;
                case Keys.D0: case Keys.NumPad0: renderer.View("iso"); return true;
                case Keys.D1: case Keys.NumPad1: renderer.View("front"); return true;
                case Keys.D3: case Keys.NumPad3: renderer.View("right"); return true;
                case Keys.D7: case Keys.NumPad7: renderer.View("top"); return true;
                case Keys.Control | Keys.D1: case Keys.Control | Keys.NumPad1: renderer.View("back"); return true;
                case Keys.Control | Keys.D3: case Keys.Control | Keys.NumPad3: renderer.View("left"); return true;
                case Keys.Control | Keys.D7: case Keys.Control | Keys.NumPad7: renderer.View("bottom"); return true;
            }
        return base.ProcessCmdKey(ref msg, k);
    }

    void RestoreBounds_()
    {
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1180, 800);
        using (var k = Registry.CurrentUser.OpenSubKey(Settings))
        {
            if (k == null) return;
            var v = Convert.ToString(k.GetValue("Window")).Split(',');
            int x, y, w, h;
            if (v.Length != 5 || !int.TryParse(v[0], out x) || !int.TryParse(v[1], out y) || !int.TryParse(v[2], out w) || !int.TryParse(v[3], out h)) return;
            var r = new Rectangle(x, y, w, h);
            if (!Screen.AllScreens.Any(s => s.WorkingArea.IntersectsWith(new Rectangle(x + 40, y, Math.Max(1, w - 80), 30)))) return;
            StartPosition = FormStartPosition.Manual; Bounds = r;
            if (v[4] == "1") WindowState = FormWindowState.Maximized;
        }
    }

    void SaveBounds()
    {
        if (fullScreen) ToggleFullScreen();
        Rectangle r = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
        try { using (var k = Registry.CurrentUser.CreateSubKey(Settings)) k.SetValue("Window", r.X + "," + r.Y + "," + r.Width + "," + r.Height + "," + (WindowState == FormWindowState.Maximized ? 1 : 0)); }
        catch (UnauthorizedAccessException) { }
    }
}

// Same order as File Explorer: part2 comes before part10.
class NaturalOrder : IComparer<string>
{
    public static readonly NaturalOrder Instance = new NaturalOrder();
    [DllImport("shlwapi", CharSet = CharSet.Unicode)] static extern int StrCmpLogicalW(string a, string b);
    public int Compare(string a, string b) { return StrCmpLogicalW(a, b); }
}
