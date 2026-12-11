// Clicks — farenin sol ve sağ tık sayısını sayan tepsi uygulaması.
// Derleme: build.ps1
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using System.Reflection;

[assembly: AssemblyTitle("Clicks")]
[assembly: AssemblyProduct("Clicks")]
[assembly: AssemblyDescription("Sol ve sağ tık sayacı")]
[assembly: AssemblyCopyright("© 2026 Berkay Çelik")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

static class Program
{
    public static readonly string InstallDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "clicks");
    public static readonly string InstallExe = Path.Combine(InstallDir, "clicks.exe");

    [STAThread]
    static void Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "--ico") { IconArt.SaveIco(args[1]); return; }

        bool created;
        using (var mutex = new Mutex(true, "Local\\clicks-tik-sayaci", out created))
        {
            if (!created)
            {
                MessageBox.Show("Clicks zaten çalışıyor. Saatin yanındaki fare simgesine bakın.",
                    "Clicks", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // Başka bir yerden (ör. Drive klasöründen) açıldıysa kendini yerel klasöre kurar,
            // böylece açılışta Drive bağlanmadan da çalışır.
            string self = Path.GetFullPath(Application.ExecutablePath);
            if (!string.Equals(self, Path.GetFullPath(InstallExe), StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    Directory.CreateDirectory(InstallDir);
                    File.Copy(self, InstallExe, true);
                    Store.SetAutostart(true);
                    mutex.ReleaseMutex();
                    Process.Start(InstallExe);
                    return;
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Kurulum yapılamadı, bu konumdan çalışacak.\n\n" + ex.Message,
                        "Clicks", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }

            Application.Run(new ClicksContext());
        }
    }
}

// ---------------------------------------------------------------- veri
static class Store
{
    static readonly string Dir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "clicks");
    static readonly string FilePath = Path.Combine(Dir, "sayac.txt");
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static long Left, Right;
    public static DateTime Since = DateTime.Now;

    public static void Load()
    {
        try
        {
            if (!File.Exists(FilePath)) { Save(); return; }
            foreach (var line in File.ReadAllLines(FilePath))
            {
                int i = line.IndexOf('=');
                if (i < 0) continue;
                string k = line.Substring(0, i).Trim(), v = line.Substring(i + 1).Trim();
                if (k == "sol") long.TryParse(v, out Left);
                else if (k == "sag") long.TryParse(v, out Right);
                else if (k == "baslangic")
                    DateTime.TryParse(v, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out Since);
            }
        }
        catch { }
    }

    public static void Save()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            string text = "sol=" + Interlocked.Read(ref Left) + "\r\n" +
                          "sag=" + Interlocked.Read(ref Right) + "\r\n" +
                          "baslangic=" + Since.ToString("o", CultureInfo.InvariantCulture) + "\r\n";
            string tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, text);
            if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null);
            else File.Move(tmp, FilePath);
        }
        catch { }
    }

    public static bool GetAutostart()
    {
        using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
            return k != null && k.GetValue("Clicks") != null;
    }

    public static void SetAutostart(bool on)
    {
        using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
        {
            string exe = File.Exists(Program.InstallExe) ? Program.InstallExe : Application.ExecutablePath;
            if (on) k.SetValue("Clicks", "\"" + exe + "\"");
            else k.DeleteValue("Clicks", false);
        }
    }
}

// ---------------------------------------------------------------- fare kancası
static class MouseHook
{
    delegate IntPtr Proc(int nCode, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll", SetLastError = true)]
    static extern IntPtr SetWindowsHookEx(int idHook, Proc fn, IntPtr hMod, uint threadId);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int n, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string name);

    const int WH_MOUSE_LL = 14, WM_LBUTTONDOWN = 0x201, WM_RBUTTONDOWN = 0x204;
    static Proc proc = Callback;   // GC toplamasın diye alanda tutuluyor
    static IntPtr hook = IntPtr.Zero;
    public static volatile bool Dirty;

    public static void Start()
    {
        if (hook == IntPtr.Zero) hook = SetWindowsHookEx(WH_MOUSE_LL, proc, GetModuleHandle(null), 0);
    }

    public static void Stop()
    {
        if (hook != IntPtr.Zero) { UnhookWindowsHookEx(hook); hook = IntPtr.Zero; }
    }

    static IntPtr Callback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            int msg = wParam.ToInt32();
            if (msg == WM_LBUTTONDOWN) { Interlocked.Increment(ref Store.Left); Dirty = true; }
            else if (msg == WM_RBUTTONDOWN) { Interlocked.Increment(ref Store.Right); Dirty = true; }
        }
        return CallNextHookEx(hook, nCode, wParam, lParam);
    }
}

// ---------------------------------------------------------------- tepsi
class ClicksContext : ApplicationContext
{
    static readonly CultureInfo TR = new CultureInfo("tr-TR");
    readonly NotifyIcon tray;
    readonly ToolStripMenuItem leftItem, rightItem, autoItem;
    readonly System.Windows.Forms.Timer uiTimer, saveTimer;
    StatsForm stats;
    long shownL = -1, shownR = -1;

    public ClicksContext()
    {
        Store.Load();

        leftItem = new ToolStripMenuItem { Enabled = false };
        rightItem = new ToolStripMenuItem { Enabled = false };
        autoItem = new ToolStripMenuItem("Windows açılınca başlat") { CheckOnClick = true, Checked = Store.GetAutostart() };
        autoItem.CheckedChanged += (s, e) => Store.SetAutostart(autoItem.Checked);

        var menu = new ContextMenuStrip();
        menu.Items.Add(leftItem);
        menu.Items.Add(rightItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Ayrıntılar…", null, (s, e) => ShowStats());
        menu.Items.Add(autoItem);
        menu.Items.Add("Sayaçları sıfırla…", null, (s, e) => Reset());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Çıkış", null, (s, e) => ExitThread());

        tray = new NotifyIcon { Icon = IconArt.TrayIcon(), ContextMenuStrip = menu, Visible = true };
        tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) ShowStats(); };

        MouseHook.Start();

        uiTimer = new System.Windows.Forms.Timer { Interval = 500 };
        uiTimer.Tick += (s, e) => Refresh();
        uiTimer.Start();

        saveTimer = new System.Windows.Forms.Timer { Interval = 10000 };
        saveTimer.Tick += (s, e) => { if (MouseHook.Dirty) { MouseHook.Dirty = false; Store.Save(); } };
        saveTimer.Start();

        SystemEvents.SessionEnding += (s, e) => Store.Save();
        Refresh();
    }

    public static string N(long v) { return v.ToString("N0", TR); }

    void Refresh()
    {
        long l = Interlocked.Read(ref Store.Left), r = Interlocked.Read(ref Store.Right);
        if (l == shownL && r == shownR) return;
        shownL = l; shownR = r;
        leftItem.Text = "Sol tık: " + N(l);
        rightItem.Text = "Sağ tık: " + N(r);
        string tip = "Clicks\nSol: " + N(l) + "\nSağ: " + N(r);
        tray.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
        if (stats != null && !stats.IsDisposed) stats.UpdateValues();
    }

    void ShowStats()
    {
        if (stats == null || stats.IsDisposed) stats = new StatsForm();
        stats.UpdateValues();
        stats.Show();
        stats.Activate();
    }

    void Reset()
    {
        if (MessageBox.Show("Sol ve sağ tık sayaçları sıfırlansın mı? Bu geri alınamaz.", "Clicks",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            return;
        Interlocked.Exchange(ref Store.Left, 0);
        Interlocked.Exchange(ref Store.Right, 0);
        Store.Since = DateTime.Now;
        Store.Save();
        Refresh();
    }

    protected override void ExitThreadCore()
    {
        MouseHook.Stop();
        Store.Save();
        tray.Visible = false;
        tray.Dispose();
        base.ExitThreadCore();
    }
}

// ---------------------------------------------------------------- ayrıntı penceresi
class StatsForm : Form
{
    readonly Label left, right, since, avg;

    public StatsForm()
    {
        Text = "Clicks";
        Icon = IconArt.TrayIcon();
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false; MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(30, 30, 32);
        ForeColor = Color.FromArgb(235, 235, 235);
        Font = new Font("Segoe UI", 10f);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(340, 230);

        left = Big(20, Color.FromArgb(255, 140, 60));
        right = Big(100, Color.FromArgb(110, 170, 255));
        Small("SOL TIK", 20, 6);
        Small("SAĞ TIK", 100, 6);
        since = new Label { Left = 20, Top = 168, Width = 310, Height = 22, ForeColor = Color.FromArgb(160, 160, 160) };
        avg = new Label { Left = 20, Top = 192, Width = 310, Height = 22, ForeColor = Color.FromArgb(160, 160, 160) };
        Controls.Add(since); Controls.Add(avg);
    }

    Label Big(int top, Color c)
    {
        var l = new Label { Left = 18, Top = top + 16, Width = 310, Height = 50, ForeColor = c,
                            Font = new Font("Segoe UI Semibold", 26f) };
        Controls.Add(l);
        return l;
    }

    void Small(string text, int top, int pad)
    {
        Controls.Add(new Label { Text = text, Left = 20, Top = top + pad - 6, Width = 200, Height = 20,
                                 ForeColor = Color.FromArgb(150, 150, 150), Font = new Font("Segoe UI", 8.5f, FontStyle.Bold) });
    }

    public void UpdateValues()
    {
        long l = Interlocked.Read(ref Store.Left), r = Interlocked.Read(ref Store.Right);
        left.Text = ClicksContext.N(l);
        right.Text = ClicksContext.N(r);
        since.Text = "Sayım başlangıcı: " + Store.Since.ToString("d MMMM yyyy", new CultureInfo("tr-TR"));
        double days = Math.Max(1.0, (DateTime.Now - Store.Since).TotalDays);
        avg.Text = "Günlük ortalama: sol " + ClicksContext.N((long)(l / days)) +
                   " · sağ " + ClicksContext.N((long)(r / days));
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); }
        else base.OnFormClosing(e);
    }
}

// ---------------------------------------------------------------- simge
static class IconArt
{
    static Icon cached;

    public static Bitmap Draw(int s)
    {
        var bmp = new Bitmap(s, s, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float pen = Math.Max(1f, s / 14f);
            float w = s * 0.64f, h = s * 0.92f;
            var r = new RectangleF((s - w) / 2f, (s - h) / 2f, w, h);
            r.Inflate(-pen / 2, -pen / 2);
            using (var path = Pill(r))
            using (var outline = new Pen(Color.FromArgb(40, 40, 44), pen))
            {
                g.FillPath(Brushes.White, path);
                float split = r.Top + r.Height * 0.42f;
                g.SetClip(path);
                using (var accent = new SolidBrush(Color.FromArgb(255, 120, 40)))
                    g.FillRectangle(accent, r.Left, r.Top, r.Width / 2f, split - r.Top);
                g.ResetClip();
                g.DrawLine(outline, r.Left, split, r.Right, split);
                g.DrawLine(outline, r.Left + r.Width / 2f, r.Top, r.Left + r.Width / 2f, split);
                g.DrawPath(outline, path);
            }
        }
        return bmp;
    }

    static GraphicsPath Pill(RectangleF r)
    {
        float d = r.Width;
        var p = new GraphicsPath();
        p.AddArc(r.Left, r.Top, d, d, 180, 180);
        p.AddArc(r.Left, r.Bottom - d, d, d, 0, 180);
        p.CloseFigure();
        return p;
    }

    public static Icon TrayIcon()
    {
        if (cached == null)
        {
            int s = Math.Max(16, SystemInformation.SmallIconSize.Width);
            using (var b = Draw(s)) cached = Icon.FromHandle(b.GetHicon());
        }
        return cached;
    }

    public static void SaveIco(string path)
    {
        int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 256 };
        var pngs = new List<byte[]>();
        foreach (int s in sizes)
            using (var b = Draw(s)) using (var ms = new MemoryStream()) { b.Save(ms, ImageFormat.Png); pngs.Add(ms.ToArray()); }

        using (var w = new BinaryWriter(File.Create(path)))
        {
            w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
            int offset = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                byte d = (byte)(sizes[i] >= 256 ? 0 : sizes[i]);
                w.Write(d); w.Write(d); w.Write((byte)0); w.Write((byte)0);
                w.Write((short)1); w.Write((short)32);
                w.Write(pngs[i].Length); w.Write(offset);
                offset += pngs[i].Length;
            }
            foreach (var p in pngs) w.Write(p);
        }
    }
}
