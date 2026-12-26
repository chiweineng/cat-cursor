using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using System.Windows.Threading;

static class Program
{
    public static readonly string Exe = Process.GetCurrentProcess().MainModule.FileName;
    const string Id = @"Local\CatCursor.App";
    static Tray tray;
    static readonly Native.CtrlHandler ctrlHandler = t => { SystemPointer.Restore(true); return false; };

    [DllImport("kernel32.dll")] static extern bool AttachConsole(int pid);

    [STAThread]
    static int Main(string[] args)
    {
        string After(string flag) { int i = Array.IndexOf(args, flag); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
        if (After("--guard") is string pid) return Guard(int.Parse(pid));
        if (After("--apply-update") is string jobId) return UpdateInstaller.Apply(jobId);
        bool testing = args.Any(a => a.EndsWith("test") || a == "--sheet" || a == "--icon" || a == "--verify-release");
        try
        {
            if (After("--sheet") is string sheet) { Still.Sheet(sheet); return 0; }
            if (After("--icon") is string icon) { Still.Ico(Style.Builtins[0], icon); return 0; }
            if (Array.IndexOf(args, "--verify-release") is int vr && vr >= 0 && vr + 2 < args.Length)
            {
                bool passed = UpdateProtocol.VerifyOfflineRelease(args[vr + 1], args[vr + 2], out string summary);
                AttachConsole(-1);
                try { Console.OutputEncoding = System.Text.Encoding.UTF8; } catch { }
                Console.WriteLine(summary);
                if (!passed) File.AppendAllText(Path.Combine(Path.GetTempPath(), "catcursor-error.txt"), summary + "\n");
                return passed ? 0 : 1;
            }
            if (After("--logictest") is string log) return SelfTest.Logic(log) ? 0 : 1;
            if (After("--screentest") is string shots) return SelfTest.Screen(shots) ? 0 : 1;
            if (After("--studiotest") is string win) return SelfTest.StudioTest(win) ? 0 : 1;
            if (After("--updatetest") is string udir) return SelfTest.UpdateTest(udir) ? 0 : 1;
            return Run(args);
        }
        catch (Exception e)
        {
            SystemPointer.Restore();
            if (testing) { File.AppendAllText(Path.Combine(Path.GetTempPath(), "catcursor-error.txt"), e + "\n"); return 3; }
            Oops(e); return 2;
        }
    }

    static int Run(string[] args)
    {
        int hi = Array.IndexOf(args, "--update-health");
        string healthJobId = hi >= 0 && hi + 1 < args.Length ? args[hi + 1] : null;
        if (UpdateInstaller.RecoverAtStartup(args, healthJobId)) return 0;

        using (var one = new Mutex(true, Id, out bool first)) using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, Id + ".Show"))
        {
            if (!first) { show.Set(); return 0; }       // already running: just open its window
            AppDomain.CurrentDomain.UnhandledException += (o, e) => SystemPointer.Restore(true);
            AppDomain.CurrentDomain.ProcessExit += (o, e) => SystemPointer.Restore();
            Native.SetConsoleCtrlHandler(ctrlHandler, true);
            using (var guard = Process.Start(new ProcessStartInfo(Exe, "--guard " + Process.GetCurrentProcess().Id) { UseShellExecute = false })) { }
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            var app = new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };
            Model model = null; Overlay overlay = null; UpdateController updater = null; RegisteredWaitHandle wait = null;
            bool shuttingDown = false;
            try
            {
                model = new Model(); overlay = new Overlay(model);
                Action shutdown = () => { if (shuttingDown) return; shuttingDown = true; overlay.Stop(); model.Save(); tray?.CloseStudio(); app.Shutdown(); };
                overlay.ExternalClose = () => { if (!shuttingDown) _ = app.Dispatcher.BeginInvoke(shutdown); };
                updater = new UpdateController(model, app.Dispatcher, () => tray?.CurrentStudio, shutdown);
                tray = new Tray(model, overlay, app, updater);
                model.Toggled += () => { if (model.set.enabled) overlay.Start(); else overlay.Stop(); };
                if (model.set.enabled) overlay.Start();
                if (!args.Contains("--background")) tray.OpenStudio();
                if (!string.IsNullOrEmpty(healthJobId)) UpdateInstaller.ReportHealthy(healthJobId);
                updater.Start();
                app.SessionEnding += (o, e) => { SystemPointer.Restore(); model.Save(); };
                wait = ThreadPool.RegisterWaitForSingleObject(show, (o, t) =>
                {
                    if (!shuttingDown) app.Dispatcher.BeginInvoke(new Action(() => { if (!shuttingDown) tray?.OpenStudio(); }));
                }, null, -1, false);
                app.Run();
                return 0;
            }
            finally
            {
                shuttingDown = true;
                if (wait != null) using (var done = new ManualResetEvent(false)) { if (wait.Unregister(done)) done.WaitOne(500); }
                updater?.Dispose();
                overlay?.Stop();
                model?.Save();
                model?.Dispose();
                tray?.Dispose();
                tray = null;
                SystemPointer.Restore();
            }
        }
    }

    /// A second, sleeping copy of the app that gives the arrow back if the first one is killed.
    static int Guard(int pid)
    {
        try { using (var p = Process.GetProcessById(pid)) p.WaitForExit(); } catch (ArgumentException) { }
        Thread.Sleep(150);
        if (!Mutex.TryOpenExisting(Id, out var again)) SystemPointer.Restore(true); else again.Dispose();     // unless it was started anew
        return 0;
    }

    static int told;
    public static void Oops(Exception e)
    {
        try { Directory.CreateDirectory(Store.Folder); File.AppendAllText(Path.Combine(Store.Folder, "errors.txt"), DateTime.Now + " " + e + "\n\n"); }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }
        if (Interlocked.Exchange(ref told, 1) == 0 && Environment.GetEnvironmentVariable("CATCURSOR_DIR") == null)
            MessageBox.Show("猫咪光标遇到异常，已停止运行：" + e.Message + "\n\n详细信息已保存至：" + Path.Combine(Store.Folder, "errors.txt"), "猫咪光标", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
}

/// The icon in the corner of the taskbar, its menu, and the shortcut.
sealed class Tray : NativeWindow, IDisposable
{
    readonly Model model; readonly Overlay overlay; readonly System.Windows.Application app; readonly UpdateController updater; readonly NotifyIcon icon;
    readonly Dictionary<string, Bitmap> thumbCache = new Dictionary<string, Bitmap>();
    Studio studio; string drawn; IntPtr handle; bool disposed;

    public System.Windows.Window CurrentStudio => studio;

    public Tray(Model m, Overlay o, System.Windows.Application a, UpdateController u)
    {
        model = m; overlay = o; app = a; updater = u; CreateHandle(new CreateParams());
        Native.RegisterHotKey(Handle, 1, 0x4000 | 1 | 2 | 4, 'C');       // Ctrl + Alt + Shift + C
        icon = new NotifyIcon { Text = "猫咪光标", ContextMenuStrip = new ContextMenuStrip { ImageScalingSize = new Size(28, 28) } };
        icon.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) OpenStudio(); };
        icon.ContextMenuStrip.Opening += (s, e) => { Fill(icon.ContextMenuStrip.Items); e.Cancel = false; };
        icon.ContextMenuStrip.Items.Add(new ToolStripMenuItem("加载中…")); Draw(); icon.Visible = true; model.Changed += Draw;
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x312) model.Toggle(!model.set.enabled);
        else if (m.Msg == 0x10) { app.Shutdown(); return; }
        else if (m.Msg == 0x16 && m.WParam != IntPtr.Zero) { overlay.Stop(); model.Save(); app.Shutdown(); }
        base.WndProc(ref m);
    }

    /// The icon follows the chosen style.
    void Draw()
    {
        if (disposed) return;
        var s = model.Current; if (drawn == s.Key) return; drawn = s.Key;
        using (var b = Still.Head(s, Math.Max(16, SystemInformation.SmallIconSize.Width)))
        {
            var h = b.GetHicon();
            var prevIcon = icon.Icon;
            icon.Icon = Icon.FromHandle(h);
            prevIcon?.Dispose();
            if (handle != IntPtr.Zero) Native.DestroyIcon(handle);
            handle = h;
        }
    }
    Bitmap CachedThumb(Style s)
    {
        if (thumbCache.TryGetValue(s.Key, out var hit)) return hit;
        if (thumbCache.Count > 40)
        {
            foreach (var old in thumbCache.Values) old.Dispose();
            thumbCache.Clear();
        }
        return thumbCache[s.Key] = Studio.ThumbPicture(s, 56);
    }
    static void ClearItems(ToolStripItemCollection l)
    {
        var old = new ToolStripItem[l.Count];
        l.CopyTo(old, 0);
        l.Clear();
        foreach (var item in old)
        {
            if (item is ToolStripMenuItem mi && mi.HasDropDownItems) ClearItems(mi.DropDownItems);
            item.Image = null;   // cached in thumbCache, not owned by item
            item.Dispose();
        }
    }
    void Fill(ToolStripItemCollection l)
    {
        if (disposed) return;
        bool dark = UiTheme.IsDark(model.set.theme);
        UiTheme.StyleTrayMenu(icon.ContextMenuStrip, dark);
        var itemPad = new Padding(4, 3, 4, 3);
        ToolStripMenuItem Add(string t, Action a, bool on = false, string keys = null, bool ok = true)
        {
            var item = new ToolStripMenuItem(t, null, (s, e) => a()) { Checked = on, ShortcutKeyDisplayString = keys, Enabled = ok, Padding = itemPad };
            l.Add(item);
            return item;
        }
        ClearItems(l);
        Add(model.set.enabled ? "关闭猫咪光标" : "开启猫咪光标", () => model.Toggle(!model.set.enabled), false, "Ctrl+Alt+Shift+C"); l.Add(new ToolStripSeparator());
        var styles = new ToolStripMenuItem("样式") { Padding = itemPad };
        var stylesDrop = (ToolStripDropDownMenu)styles.DropDown;
        stylesDrop.ImageScalingSize = new Size(28, 28);
        UiTheme.StyleTrayDropDown(stylesDrop, dark);
        foreach (var s in model.All) { string id = s.id; styles.DropDownItems.Add(new ToolStripMenuItem(s.name, CachedThumb(s), (o, e) => model.Select(id)) { Checked = id == model.Current.id, Padding = itemPad }); }
        l.Add(styles);
        Add(overlay.HasYarn ? "收起毛线球" : "丢个毛线球", overlay.ToggleYarn, ok: model.set.enabled);
        Add("音效", () => { model.set.sounds = !model.set.sounds; model.SaveSoon(); model.Sound(Act.meow); }, model.set.sounds); l.Add(new ToolStripSeparator());
        Add("自定义…", OpenStudio);
        Add(updater != null ? updater.MenuLabel : "检查更新…", () => updater?.CheckManual(), ok: updater != null && !updater.Busy);
        var quit = Add("退出猫咪光标", app.Shutdown);
        quit.ForeColor = UiPalette.GdiColor(UiTheme.ForDark(dark).DangerHex);
    }
    public void CloseStudio() { if (studio != null) { studio.Close(); studio = null; } }
    public void OpenStudio()
    {
        if (disposed) return;
        if (studio == null)
        {
            studio = new Studio(model, 0, updater, () => overlay.HasYarn, overlay.ToggleYarn, h => overlay.YarnChanged += h, h => overlay.YarnChanged -= h);
            studio.Closed += (o, e) => studio = null;
            System.Windows.Forms.Integration.ElementHost.EnableModelessKeyboardInterop(studio);
        }
        if (studio.WindowState == System.Windows.WindowState.Minimized) studio.WindowState = System.Windows.WindowState.Normal;
        studio.Show(); studio.Activate();
    }
    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        model.Changed -= Draw;
        if (Handle != IntPtr.Zero) Native.UnregisterHotKey(Handle, 1);
        icon.Visible = false;
        if (icon.ContextMenuStrip != null)
        {
            ClearItems(icon.ContextMenuStrip.Items);
            icon.ContextMenuStrip.Dispose();
            icon.ContextMenuStrip = null;
        }
        var oldIcon = icon.Icon;
        icon.Icon = null;
        oldIcon?.Dispose();
        icon.Dispose();
        if (handle != IntPtr.Zero) { Native.DestroyIcon(handle); handle = IntPtr.Zero; }
        foreach (var b in thumbCache.Values) b.Dispose();
        thumbCache.Clear();
        if (Handle != IntPtr.Zero) DestroyHandle();
    }
}
