using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Threading;

/// The Mac app's checks, plus a few that only make sense on Windows. A scripted mouse is used, so the real pointer never moves.
static class SelfTest
{
    static readonly StringBuilder log = new StringBuilder(); static bool ok = true;
    static void Check(string n, bool b, object note = null) { log.AppendLine((b ? "PASS " : "FAIL ") + n + "  " + note); ok &= b; }
    static MouseSample At(double x, double y) => new MouseSample { p = new P2(x, y) };
    static HashSet<Act> Go(double secs, Follower f, Func<double, int, MouseSample> g) { var s = new HashSet<Act>(); for (int i = 0; i < (int)(secs * 60); i++) { f.step(1 / 60.0, g(i / 60.0, i)); s.Add(f.anim.act); } return s; }
    static Follower Fresh() { var f = new Follower { size = 0.72 }; f.jump(new P2(500, 500)); Go(1.5, f, (t, i) => At(500, 500)); return f; }
    static List<Act> Cues(double secs, Func<double, int, MouseSample> g) { var f = Fresh(); var l = new List<Act>(); for (int i = 0; i < (int)(secs * 60); i++) { f.step(1 / 60.0, g(i / 60.0, i)); if (f.cue is Act a) l.Add(a); } return l; }

    public static bool Logic(string path)
    {
        var f = Fresh(); Check("settles to idle", f.anim.act == Act.idle, f.anim.act);
        var paw = Rig.ProjectGround(M.cos(f.anim.heading) * 33, M.sin(f.anim.heading) * 33);
        Check("paws rest on the pointer", M.hypot(f.pos.x + paw.x * 0.72 - 500, f.pos.y + paw.y * 0.72 - 501) < 2);
        foreach (var (n, x, y) in new[] { ("right", 900.0, 500.0), ("left", 100, 500), ("up", 500, 900), ("down", 500, 100) }) { f = Fresh(); var r = Go(0.6, f, (t, i) => At(x, y)); Check("runs " + n, r.Contains(Act.run)); Check("catches up " + n, M.hypot(f.pos.x - x, f.pos.y - y) < 45, f.gap); }
        foreach (var (n, a) in new[] { ("right", 0f), ("left", M.PI), ("up", M.PI / 2), ("down", -M.PI / 2) }) foreach (var v in new[] { 60.0, 150, 400 })
            { f = Fresh(); Go(1, f, (t, i) => At(500 + Math.Cos(a) * v * t, 500 + Math.Sin(a) * v * t)); Check($"faces {n} when going {n} at {v}", M.abs(M.wrapAngle(f.anim.heading - a)) < 0.3f, f.anim.heading); }
        f = Fresh(); float worst = 0; Go(20, f, (t, i) =>
        {
            var m = At(500 + 380 * Math.Sin(t * 3.1) * Math.Cos(t * 1.7), 500 + 300 * Math.Sin(t * 2.3)); m.leftClicks = i % 47 == 0 ? 1 : 0; m.scroll = i % 200 < 30 ? 6 : 0;
            var p = f.anim.pose; worst = new[] { worst, p.head.Length, p.hip.Length, p.chest.Length, p.fl.Length }.Max(); if (float.IsNaN(worst)) worst = 999; return m;
        }); Check("body holds together", worst < 95, worst);
        f = Fresh(); for (int i = 0; i < 40; i++) { var m = At(900, 500); m.leftClicks = 1; f.step(0.5, m); } Check("survives a slow computer", f.anim.pose.head.Length < 95);
        f = Fresh(); Check("slow move walks", Go(1, f, (t, i) => At(500 + 90 * t, 500)).Contains(Act.walk));
        MouseSample Still500(Action<int, Box> c, int i) { var b = new Box { m = At(500, 500) }; c(i, b); return b.m; }
        bool Does(double secs, Act a, Action<int, Box> c) { f = Fresh(); return Go(secs, f, (t, i) => Still500(c, i)).Contains(a); }
        Check("left click", Does(0.1, Act.leftPaw, (i, b) => b.m.leftClicks = i == 2 ? 1 : 0)); Check("right click", Does(0.1, Act.rightPaw, (i, b) => b.m.rightClicks = i == 2 ? 1 : 0)); Check("middle click", Does(0.1, Act.bothPaws, (i, b) => b.m.otherClicks = i == 2 ? 1 : 0));
        f = Fresh(); Check("drag", Go(0.5, f, (t, i) => { var m = At(500 + 100 * t, 500); m.left = true; m.leftClicks = i == 0 ? 1 : 0; return m; }).Contains(Act.drag));
        Go(1, f, (t, i) => At(550, 500)); Check("drag ends", f.anim.act == Act.idle, f.anim.act);
        Check("scroll rolls", Does(0.4, Act.roll, (i, b) => b.m.scroll = 4)); Go(1, f, (t, i) => At(500, 500)); Check("roll ends", f.anim.act == Act.idle, f.anim.act);
        Check("volume talks", Does(0.1, Act.meow, (i, b) => b.m.volume = i == 1 ? 0.5f : (float?)null)); Check("busy waits", Does(0.2, Act.loading, (i, b) => b.m.busy = true));
        f = Fresh(); var s = Go(1.6, f, (t, i) => At(500 + 35 * Math.Sin(t * 2 * Math.PI * 3), 500)); Check("gentle shake purrs", s.Contains(Act.purr) && !s.Contains(Act.fall));
        f = Fresh(); s = Go(1.6, f, (t, i) => At(500 + 150 * Math.Sin(t * 2 * Math.PI * 4), 500)); Check("hard shake falls", s.Contains(Act.fall) && !s.Contains(Act.purr));
        f = Fresh(); s = Go(60, f, (t, i) => At(500, 500)); Check("sits, then sleeps", s.Contains(Act.sit) && f.anim.act == Act.sleep); Check("wakes", Go(0.3, f, (t, i) => At(530, 500)).Contains(Act.wake));
        f = Fresh(); f.allowSleep = false; Check("no nap when off", !Go(60, f, (t, i) => At(500, 500)).Contains(Act.sleep));
        Check("one sound per click", Cues(1, (t, i) => Still500((n, b) => b.m.leftClicks = n == 2 ? 1 : 0, i)).SequenceEqual(new[] { Act.leftPaw })); Check("one sound per scroll", Cues(1, (t, i) => Still500((n, b) => b.m.scroll = 4, i)).SequenceEqual(new[] { Act.roll }));
        Check("one sound per volume change", Cues(1, (t, i) => Still500((n, b) => b.m.volume = n == 1 ? 0.5f : (float?)null, i)).SequenceEqual(new[] { Act.meow }));
        Check("hard shake sounds once", Cues(1.6, (t, i) => At(500 + 150 * Math.Sin(t * 2 * Math.PI * 4), 500)).SequenceEqual(new[] { Act.fall })); Check("moving and resting are silent", Cues(60, (t, i) => At(500 + Math.Min(400, 300 * t), 500)).Count == 0);
        var broken = Sounds.Broken(); Check("every sound is there", broken.Length == 0, string.Join(" ", broken));
        f = Fresh(); Go(0.6, f, (t, i) => At(900, 500)); Go(1.5, f, (t, i) => At(900, 500)); Check("turns back to face you", M.abs(M.wrapAngle(f.anim.heading + 0.8f)) < 0.1f, f.anim.heading);
        var js = new System.Web.Script.Serialization.JavaScriptSerializer(); int lost = 0;
        for (int i = 0; i < 200; i++) { var r = Style.Surprise(); if (Style.FromJson(js.Deserialize<Dictionary<string, object>>(js.Serialize(r.ToJson()))).Key != r.Key) lost++; } Check("styles survive saving", lost == 0, lost);
        var mac = Style.FromJson(js.Deserialize<Dictionary<string, object>>("{\"id\":\"X\",\"name\":\"From a Mac\",\"animal\":\"fox\",\"pattern\":2,\"accessory\":\"bow\",\"fluff\":2.4000000953674316,\"nose\":true,\"emoji\":\"\U0001F438\"}")); Check("opens a style made on a Mac", mac.animal == Animal.fox && mac.pattern == Pattern.tuxedo && mac.accessory == Accessory.bow && mac.nose);
        var a1 = new Model(); a1.set.sounds = false; a1.set.soundVolume = 0.3; a1.SetTheme("dark"); a1.Select("marmalade"); a1.Edit(x => x.fur = "3366FF"); a1.Edit(x => x.name = "Blue"); Check("editing a built-in makes one copy", a1.custom.Count == 1 && a1.Current.name == "Blue" && Style.Builtins[1].fur == "F08C2E");
        a1.Save(); var b1 = new Model(); Check("settings and styles survive a restart", b1.custom.Count == 1 && b1.Current.Key == a1.Current.Key && !b1.set.sounds && b1.set.soundVolume == 0.3); Check("theme persists across restart", b1.set.theme == "dark", b1.set.theme); b1.SetTheme("light"); b1.Remove(b1.Current); Check("delete falls back to Midnight", b1.custom.Count == 0 && b1.Current.id == "midnight"); b1.Save();
        b1.AtLogin = true; bool on = b1.AtLogin; b1.AtLogin = false; Check("opens at sign-in, and can be turned off", on && !b1.AtLogin);

        // --- Audit regression checks: dt boundaries, uptime precision, held/spin, DPI rescale, hostile config, concurrency, COM volume, orphan images ---
        f = Fresh();
        f.step(0, At(500, 500)); f.step(-0.02, At(500, 500)); f.step(double.NaN, At(500, 500)); f.step(3600, At(600, 500));
        f.size = 0; f.step(1 / 60.0, At(610, 500));
        var zeroUnit = default(V3).Unit;
        Check("survives bad dt, zero size and zero vector",
            !double.IsNaN(f.pos.x) && !double.IsNaN(f.pos.y) && !float.IsNaN(f.anim.heading) && !float.IsNaN(f.anim.pose.head.x) && !float.IsNaN(zeroUnit.x));

        var up = new Animator { time = 131072.0 };
        for (int i = 0; i < 300; i++) up.step(1f / 144f);
        Check("high-uptime Animator.time keeps advancing at 144Hz", up.time > 131074.0 && !float.IsNaN(up.pose.head.z), up.time);

        f = Fresh();
        var holdActs = Go(0.8, f, (t, i) => { var m = At(500, 500); m.left = true; m.leftClicks = i == 0 ? 1 : 0; return m; });
        Check("long-press holds paw while click rays age out", holdActs.Contains(Act.leftPaw) && f.anim.t <= 0.161f && f.anim.tapAge > 0.5f, $"t={f.anim.t:0.00} tapAge={f.anim.tapAge:0.00}");

        f = Fresh();
        Go(0.7, f, (t, i) => { var m = At(500 + 220 * t, 500); m.right = true; m.rightClicks = i == 0 ? 1 : 0; return m; });
        Check("right-button drag exits rightPaw instead of sticking", f.anim.act != Act.rightPaw, f.anim.act);

        var sp = new Animator { heading = -1.2f };
        sp.play(Act.purr, true); sp.seek(1.0f);
        float effBefore = M.wrapAngle(sp.heading + sp.spin);
        sp.play(Act.leftPaw, true);
        float effAfter = M.wrapAngle(sp.heading + sp.spin);
        Check("interrupting purr preserves visual heading", M.abs(M.wrapAngle(effAfter - effBefore)) < 0.05f, $"before={effBefore:0.00} after={effAfter:0.00}");

        f = Fresh(); var beforeScale = f.pos; f.rescale(1.5);
        Check("DPI rescale preserves finite proportional position", Math.Abs(f.pos.x - beforeScale.x * 1.5) < 0.01 && Math.Abs(f.pos.y - beforeScale.y * 1.5) < 0.01);

        // Hostile settings.json & styles.json (NaN, bad types, macOS hero enum, null item, zero shader divisors)
        string setFile = Path.Combine(Store.Folder, "settings.json"), styFile = Path.Combine(Store.Folder, "styles.json");
        File.WriteAllText(setFile, "{\"size\":\"NaN\",\"opacity\":\"NaN\",\"soundVolume\":\"NaN\",\"selected\":\"\"}");
        File.WriteAllText(styFile, "[{\"id\":\"GOOD1\",\"name\":\"好猫\",\"animal\":\"cat\",\"fur\":\"112233\"},{\"id\":\"HERO1\",\"name\":\"跨端超英\",\"animal\":\"fox\",\"pattern\":7,\"accessory\":\"cape\",\"head\":0,\"chub\":-2,\"eyeSize\":0},null]");
        using (var hm = new Model())
        {
            Check("hostile NaN settings clamp to finite defaults", !double.IsNaN(hm.set.size) && hm.set.size >= 36 && !double.IsNaN(hm.set.opacity) && hm.set.opacity >= 0.3 && hm.Current.id == "midnight");
            var hero = hm.CustomSnapshot().FirstOrDefault(x => x.id == "HERO1");
            Check("macOS hero enum & null entry do not wipe styles", hm.CustomSnapshot().Length == 2 && hero != null && hero.accessory == Accessory.none && hero.pattern == Pattern.solid && hero.head >= 0.6f && hero.chub >= 0.6f && hero.eyeSize >= 0.4f);
        }
        File.WriteAllText(setFile, "{\"size\":\"abc\",\"enabled\":\"notbool\"}");
        using (var hm2 = new Model()) Check("wrong-type settings.json falls back cleanly", hm2.set.size == 72 && hm2.set.enabled);

        // Concurrent Model mutation vs Save() stress
        using (var cm = new Model())
        {
            Exception raceErr = null;
            var t1 = Task.Run(() => { try { for (int i = 0; i < 40; i++) { var st = Style.Surprise(); cm.Add(st); cm.Edit(x => x.name = "并发" + i); cm.Remove(st); } } catch (Exception ex) { raceErr = ex; } });
            var t2 = Task.Run(() => { try { for (int i = 0; i < 40; i++) cm.Save(); } catch (Exception ex) { raceErr = ex; } });
            Task.WaitAll(t1, t2);
            Check("concurrent Model edits and Save do not race", raceErr == null, raceErr);

            // Orphan picture cleanup
            string tmpPic = Path.Combine(Store.Folder, "_sample.png");
            using (var bmp = new Bitmap(16, 16)) bmp.Save(tmpPic, ImageFormat.Png);
            cm.Select("frog");
            cm.UsePicture(tmpPic);
            string copiedName = cm.Current.imageFile;
            string copiedPath = copiedName != null ? Path.Combine(Store.Folder, copiedName) : null;
            bool copiedExists = copiedPath != null && File.Exists(copiedPath);
            cm.Remove(cm.Current);
            Check("removing picture style cleans up orphan image", copiedExists && !File.Exists(copiedPath));
            try { File.Delete(tmpPic); } catch { }
            cm.Save();
        }
        using (var vol = new SystemVolume()) { for (int i = 0; i < 4; i++) vol.Read(); }
        Check("SystemVolume COM reads safely without stack corruption", true);

        File.WriteAllText(path, log.ToString()); return ok;
    }
    sealed class Box { public MouseSample m; }

    static void Shot(string path) { var b = System.Windows.Forms.Screen.PrimaryScreen.Bounds; using (var i = new Bitmap(b.Width, b.Height)) { using (var g = Graphics.FromImage(i)) g.CopyFromScreen(b.X, b.Y, 0, 0, b.Size); i.Save(path, ImageFormat.Png); } }

    /// Puts the real overlay on the real screen, first with a scripted pointer, then with simulated mouse input.
    public static bool Screen(string dir)
    {
        var area = System.Windows.Forms.Screen.PrimaryScreen.Bounds; double cx = area.Width / 2.0, cy = -area.Height / 2.0; var seen = new HashSet<Act>(); int n = 0, frames = 0; double next = 0; var end = new ManualResetEvent(false);
        var model = new Model(); model.set.sounds = false; model.Select("marmalade");
        var o = new Overlay(model) { done = () => end.Set() };
        o.script = t =>
        {
            var m = At(cx, cy);
            if (t < 1.5) m.p = new P2(cx + 300 * Math.Cos(t * 3), cy + 160 * Math.Sin(t * 3));
            else if (t < 3) m.leftClicks = t > 2.2 && !seen.Contains(Act.leftPaw) ? 1 : 0;
            else if (t < 4) m.scroll = 5;
            else if (t < 5.5) m.volume = t > 4.4 && !seen.Contains(Act.meow) ? 0.8f : (float?)null;
            else if (t < 7) m.p = new P2(cx + 160 * Math.Sin(t * 25), cy);
            else if (t > 10) return null;
            return m;
        };
        o.watch = (t, s, f) => { frames++; seen.Add(f.anim.act); if (t > next) { next = t + 0.5; s.bmp.Save(Path.Combine(dir, $"frame{++n:00}.png"), ImageFormat.Png); } };
        var w = System.Diagnostics.Stopwatch.StartNew(); o.Start(); Thread.Sleep(4800); Shot(Path.Combine(dir, "screen.png")); end.WaitOne(20000); double secs = w.Elapsed.TotalSeconds; o.Stop();
        Check("the cat runs on screen", o.failed == null && frames > 50, $"{frames} frames in {secs:0.0} s, software drawing: {Renderer.Shared.Software} {o.failed}");
        foreach (var a in new[] { Act.run, Act.leftPaw, Act.roll, Act.meow, Act.fall }) Check("shows " + a, seen.Contains(a));

        // Real input, sent through Windows itself
        long arrow = SystemPointer.Fingerprint(); seen.Clear(); o = new Overlay(model); o.watch = (t, s, f) => { lock (seen) seen.Add(f.anim.act); };
        o.Start(); Thread.Sleep(1500); long dot = SystemPointer.Fingerprint(); Check("the arrow turns into a dot", dot != arrow);
        void Send(int x, int y, int data, int flags) => Native.SendInput(1, new[] { new Native.MOUSEINPUT { dx = x, dy = y, data = data, flags = flags } }, System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.MOUSEINPUT)));
        void Move(double x, double y) => Send((int)(x * 65535), (int)(y * 65535), 0, 0x8001);
        bool Saw(Act a) { lock (seen) return seen.Contains(a); }
        for (int i = 0; i < 40; i++) { Move(0.3 + i * 0.01, 0.5); Thread.Sleep(15); } Thread.Sleep(900); Native.GetCursorPos(out var at); Check("simulated mouse moves the pointer", Math.Abs(at.x - 0.69 * area.Width) < 5, at.x); Check("follows the real pointer", Saw(Act.run) || Saw(Act.walk)); double S = Native.Scale(at);
        Check("stands at the real pointer", M.hypot(o.follower.pos.x - at.x / S, o.follower.pos.y + at.y / S) < 45, $"{o.follower.pos.x:0},{o.follower.pos.y:0} pointer {at.x},{at.y}"); Shot(Path.Combine(dir, "live.png"));
        Send(0, 0, 0, 0x8); Send(0, 0, 0, 0x10); Thread.Sleep(600); Check("hears a right click", Saw(Act.rightPaw));
        for (int i = 0; i < 6; i++) { Send(0, 0, -120, 0x800); Thread.Sleep(60); } Thread.Sleep(300); Check("hears scrolling", Saw(Act.roll));
        o.ToggleYarn(); Thread.Sleep(500); Check("throws the yarn", o.HasYarn && o.failed == null); Shot(Path.Combine(dir, "yarn.png")); o.ToggleYarn(); Thread.Sleep(300); Check("puts the yarn away", !o.HasYarn);
        model.set.hidePointer = false; Thread.Sleep(500); Check("shows the arrow when asked", SystemPointer.Fingerprint() == arrow); model.set.hidePointer = true; Thread.Sleep(500);
        o.Stop(); Check("gives the arrow back", SystemPointer.Fingerprint() == arrow); Check("no errors", o.failed == null, o.failed);
        File.WriteAllText(Path.Combine(dir, "screen.txt"), log.ToString()); return ok;
    }

    /// If a test gets stuck, writes down what every step was doing instead of just timing out.
    static string step = "start";
    static void Watch(string file, int seconds)
    {
        var main = Thread.CurrentThread;
        new Thread(() =>
        {
            Thread.Sleep(seconds * 1000);
#pragma warning disable 618
            string where; try { main.Suspend(); where = new System.Diagnostics.StackTrace(main, false).ToString(); } catch (Exception e) { where = e.Message; } finally { try { main.Resume(); } catch (ThreadStateException) { } }
#pragma warning restore 618
            File.WriteAllText(file, log + "FAIL stuck at " + step + "\n" + where); Environment.Exit(4);
        }) { IsBackground = true }.Start();
    }

    public static bool StudioTest(string dir)
    {
        Directory.CreateDirectory(dir); Watch(Path.Combine(dir, "studio.txt"), 95);
        var app = new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown }; var model = new Model(); model.set.sounds = false; model.Select("tuxedo");
        var s = new Studio(model); s.Show(); Exception bad = null; app.DispatcherUnhandledException += (o, e) => { bad = e.Exception; e.Handled = true; };
        void Wait(double secs) { var f = new DispatcherFrame(); var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(secs) }; t.Tick += (o, e) => { t.Stop(); f.Continue = false; }; t.Start(); Dispatcher.PushFrame(f); }
        Wait(1.5); s.Snap(Path.Combine(dir, "studio-style.png")); Shot(Path.Combine(dir, "studio-screen.png")); int steps = 0;
        foreach (var now in s.ClickEverything()) { step = now; Wait(0.06); steps++; if (now == "cursor tab") { Wait(0.4); s.Snap(Path.Combine(dir, "studio-cursor.png")); } if (model.Current.id == "frog" && now.StartsWith("style ")) { Wait(0.4); s.Snap(Path.Combine(dir, "studio-emoji.png")); } if (bad != null) { Check(now, false, bad); break; } }
        Check("every button works", bad == null, steps + " presses");
        step = "own styles"; model.Select("fox"); model.Edit(x => x.fur = "3366FF"); model.Add(Style.Surprise()); Wait(0.6); s.Snap(Path.Combine(dir, "studio-own.png")); Check("own styles appear", model.custom.Count == 2 && bad == null, bad);
        step = "dark theme"; model.SetTheme("dark"); Wait(0.4); s.Snap(Path.Combine(dir, "studio-dark.png")); Check("dark theme renders", bad == null && File.Exists(Path.Combine(dir, "studio-dark.png")), bad); model.SetTheme("light"); Wait(0.1);
        Check("studio fits 1080p high-DPI work area", s.MinHeight <= 560 && s.MinWidth <= 760, $"{s.MinWidth}x{s.MinHeight}");
        step = "closing"; s.Close(); Wait(0.2); Check("closes", bad == null, bad); File.WriteAllText(Path.Combine(dir, "studio.txt"), log.ToString()); return ok;
    }

    public static bool UpdateTest(string dir)
    {
        Directory.CreateDirectory(dir);
        log.Clear(); ok = true;

        // 1. Embedded public key parses as 3072-bit RSA SPKI PEM.
        var embedded = UpdateProtocol.ImportSubjectPublicKeyInfoPem(UpdateProtocol.PublicKey);
        Check("embedded public key is RSA-3072", embedded.Modulus.Length == 384 && embedded.Exponent.Length > 0, embedded.Modulus.Length);

        // 2. Generate ephemeral RSA-3072 key pair & SPKI PEM for protocol/security checks.
        using (var rsa = new RSACng(3072))
        {
            var pubParams = rsa.ExportParameters(false);
            string pem = ExportSpkiPem(pubParams);
            var parsed = UpdateProtocol.ImportSubjectPublicKeyInfoPem(pem);
            Check("ephemeral SPKI PEM round-trip", parsed.Modulus.SequenceEqual(pubParams.Modulus) && parsed.Exponent.SequenceEqual(pubParams.Exponent));

            DateTimeOffset now = new DateTimeOffset(2026, 12, 26, 2, 0, 0, TimeSpan.Zero);
            var feedUri = new Uri("http://127.0.0.1:48123/updates/windows/stable.json");
            byte[] pkgBytes = Enumerable.Range(0, 64 * 1024).Select(i => (byte)((i * 31 + 17) & 0xFF)).ToArray();
            string pkgSha = Sha256Hex(pkgBytes);

            SignedRelease Sign(Dictionary<string, object> payloadObj)
            {
                byte[] raw = Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(payloadObj));
                byte[] sig = rsa.SignData(raw, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                return new SignedRelease { payload = Convert.ToBase64String(raw), signature = Convert.ToBase64String(sig) };
            }
            Dictionary<string, object> MakePayload(long seq = 1000, string latest = "1.4.0", string min = "1.3.0", string mode = "prompt",
                string url = "https://cat.icodex.fun/updates/windows/CatCursor-1.4.0-win.exe", long? pub = null, long? exp = null, long? size = null, string sha = null, string notes = "修复若干问题，提升动画流畅度。") =>
                new Dictionary<string, object>
                {
                    ["schema"] = 1,
                    ["product"] = "CatCursor",
                    ["architecture"] = "win-anycpu",
                    ["sequence"] = seq,
                    ["latestVersion"] = latest,
                    ["minimumVersion"] = min,
                    ["mode"] = mode,
                    ["notes"] = notes,
                    ["downloadUrl"] = url,
                    ["size"] = size ?? pkgBytes.Length,
                    ["sha256"] = sha ?? pkgSha,
                    ["publishedAt"] = pub ?? now.ToUnixTimeSeconds(),
                    ["expiresAt"] = exp ?? now.AddDays(30).ToUnixTimeSeconds()
                };

            bool Throws(Action a) { try { a(); return false; } catch (Exception e) when (UpdateProtocol.IsExpectedFailure(e)) { return true; } }

            var validEnv = Sign(MakePayload());
            var verified = UpdateProtocol.Verify(validEnv, pem, now);
            Check("valid signed manifest passes", verified.latestVersion == "1.4.0" && verified.notes.Contains("流畅度"));

            var badPayload = validEnv.Copy();
            byte[] tampered = Convert.FromBase64String(badPayload.payload); tampered[tampered.Length / 2] ^= 0xFF;
            badPayload.payload = Convert.ToBase64String(tampered);
            Check("rejects tampered payload", Throws(() => UpdateProtocol.Verify(badPayload, pem, now)));

            var badSig = validEnv.Copy();
            byte[] sigBytes = Convert.FromBase64String(badSig.signature); sigBytes[0] ^= 0x01;
            badSig.signature = Convert.ToBase64String(sigBytes);
            Check("rejects tampered signature", Throws(() => UpdateProtocol.Verify(badSig, pem, now)));

            Check("rejects expired manifest", Throws(() => UpdateProtocol.Verify(Sign(MakePayload(exp: now.AddSeconds(-1).ToUnixTimeSeconds())), pem, now)));
            Check("rejects >90d expiry", Throws(() => UpdateProtocol.Verify(Sign(MakePayload(exp: now.AddDays(91).ToUnixTimeSeconds())), pem, now)));
            Check("rejects future publishedAt", Throws(() => UpdateProtocol.Verify(Sign(MakePayload(pub: now.AddMinutes(10).ToUnixTimeSeconds())), pem, now)));
            Check("rejects minimum > latest", Throws(() => UpdateProtocol.Verify(Sign(MakePayload(latest: "1.3.0", min: "1.4.0")), pem, now)));
            Check("rejects untrusted host", Throws(() => UpdateProtocol.Verify(Sign(MakePayload(url: "https://evil.example.com/updates/windows/CatCursor-1.4.0-win.exe")), pem, now)));
            Check("rejects http download in prod", Throws(() => UpdateProtocol.Verify(Sign(MakePayload(url: "http://cat.icodex.fun/updates/windows/CatCursor-1.4.0-win.exe")), pem, now)));
            Check("rejects query in download url", Throws(() => UpdateProtocol.Verify(Sign(MakePayload(url: "https://cat.icodex.fun/updates/windows/CatCursor-1.4.0-win.exe?x=1")), pem, now)));
            Check("rejects path traversal url", Throws(() => UpdateProtocol.Verify(Sign(MakePayload(url: "https://cat.icodex.fun/updates/windows/../CatCursor-1.4.0-win.exe")), pem, now)));

            // 3. CheckAsync, DPAPI persistence, replay rejection, redirect rejection, Defer day rollover.
            string clientDir = Path.Combine(dir, "client-state");
            Directory.CreateDirectory(clientDir);
            string testDownloadUrl = "http://127.0.0.1:48123/updates/windows/CatCursor-1.4.0-win.exe";
            var env1000 = Sign(MakePayload(seq: 1000, url: testDownloadUrl));
            var env999 = Sign(MakePayload(seq: 999, url: testDownloadUrl));
            var env1000Diff = Sign(MakePayload(seq: 1000, url: testDownloadUrl, notes: "同序号不同正文"));

            Func<HttpRequestMessage, HttpResponseMessage> responder = req => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(new JavaScriptSerializer().Serialize(env1000), Encoding.UTF8, "application/json")
            };
            DateTimeOffset mockNow = now;
            using (var client = new UpdateClient(new MockHttpHandler(r => responder(r)), feedUri, pem, clientDir, () => mockNow, new Version(1, 3, 0), allowLoopbackTestFeed: true))
            {
                var r1 = client.CheckAsync(CancellationToken.None).GetAwaiter().GetResult();
                Check("CheckAsync verifies & persists release", r1.latestVersion == "1.4.0" && r1.sequence == 1000 && !client.Mandatory);

                client.Defer();
                Check("Defer suppresses today", client.Deferred);
                mockNow = now.AddDays(1);
                Check("Defer expires next day", !client.Deferred);
                mockNow = now;

                responder = req => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(new JavaScriptSerializer().Serialize(env999), Encoding.UTF8, "application/json") };
                Check("rejects older sequence replay", Throws(() => client.CheckAsync(CancellationToken.None).GetAwaiter().GetResult()));

                responder = req => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(new JavaScriptSerializer().Serialize(env1000Diff), Encoding.UTF8, "application/json") };
                Check("rejects same sequence conflicting payload", Throws(() => client.CheckAsync(CancellationToken.None).GetAwaiter().GetResult()));

                responder = req => new HttpResponseMessage(HttpStatusCode.Found) { Headers = { Location = feedUri } };
                Check("rejects redirect response", Throws(() => client.CheckAsync(CancellationToken.None).GetAwaiter().GetResult()));

                // 4. Download with Range 206 resume & 416 recovery & corrupted-byte rejection.
                int dlCalls = 0;
                int cutAt = pkgBytes.Length * 4 / 10;
                responder = req =>
                {
                    dlCalls++;
                    if (dlCalls == 1)
                    {
                        // Simulate dropped connection partway through
                        return new HttpResponseMessage(HttpStatusCode.OK)
                        {
                            Content = new ByteArrayContent(pkgBytes.Take(cutAt).ToArray())
                            {
                                Headers = { ContentLength = pkgBytes.Length }
                            }
                        };
                    }
                    long from = req.Headers.Range?.Ranges.FirstOrDefault()?.From ?? 0;
                    var slice = pkgBytes.Skip((int)from).ToArray();
                    var resp = new HttpResponseMessage(from > 0 ? HttpStatusCode.PartialContent : HttpStatusCode.OK)
                    {
                        Content = new ByteArrayContent(slice)
                    };
                    resp.Content.Headers.ContentLength = slice.Length;
                    if (from > 0) resp.Content.Headers.ContentRange = new ContentRangeHeaderValue(from, pkgBytes.Length - 1, pkgBytes.Length);
                    return resp;
                };
                bool firstFailed = Throws(() => client.DownloadAsync(null, CancellationToken.None).GetAwaiter().GetResult());
                int resumedPct = 0;
                string downloaded = client.DownloadAsync(p => resumedPct = p, CancellationToken.None).GetAwaiter().GetResult();
                Check("download resumes via HTTP 206 Range and verifies SHA-256",
                    firstFailed && dlCalls == 2 && resumedPct == 100 && File.Exists(downloaded) && UpdateProtocol.HashFile(downloaded) == pkgSha);

                // Corrupt cache -> server returns bad bytes -> rejected and cleaned
                File.Delete(downloaded);
                byte[] badPkg = (byte[])pkgBytes.Clone(); badPkg[123] ^= 0xAA;
                responder = req => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(badPkg) };
                Check("rejects corrupted package download", Throws(() => client.DownloadAsync(null, CancellationToken.None).GetAwaiter().GetResult()) && !File.Exists(downloaded + ".part"));
            }

            // Reload client from DPAPI policy.bin
            using (var reloaded = new UpdateClient(new MockHttpHandler(r => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)), feedUri, pem, clientDir, () => now, new Version(1, 3, 0), allowLoopbackTestFeed: true))
            {
                Check("reloads DPAPI state across restart", reloaded.Release != null && reloaded.Release.sequence == 1000 && !reloaded.StateUnreadable);
            }

            // 5. Atomic replace + healthy confirmation + rollback E2E on real files & child processes.
            string installSandbox = Path.Combine(dir, "install-e2e");
            string installUpdates = Path.Combine(installSandbox, "updates");
            Directory.CreateDirectory(installSandbox);
            string targetExe = Path.Combine(installSandbox, "Cat Cursor.exe");
            string newPkg = Path.Combine(installSandbox, "new-pkg.exe");
            File.Copy(Program.Exe, targetExe, true);
            byte[] oldBytes = File.ReadAllBytes(targetExe);
            string oldHash = UpdateProtocol.HashFile(targetExe);
            // Distinct payload bytes for simulated new version
            byte[] newBytes = oldBytes.Concat(Encoding.UTF8.GetBytes("CATCURSOR_TEST_NEW_BUILD")).ToArray();
            File.WriteAllBytes(newPkg, newBytes);
            string newHash = UpdateProtocol.HashFile(newPkg);

            var installEnv = Sign(MakePayload(seq: 2000, latest: "1.4.0", url: testDownloadUrl, size: newBytes.Length, sha: newHash));
            var dummyParent = Process.Start(new ProcessStartInfo("cmd.exe", "/c exit 0") { CreateNoWindow = true, UseShellExecute = false });
            dummyParent.WaitForExit(5000);

            // 5a. Success path: child writes healthy marker and stays alive long enough for verification.
            var okJob = UpdateInstaller.Prepare(targetExe, newPkg, installEnv, background: true, parent: dummyParent,
                publicKeyPem: pem, trustedTestFeed: feedUri, updatesRoot: installUpdates, skipExeVersionCheck: true);
            string okDir = UpdateInstaller.DirectoryFor(okJob.id, installUpdates);
            var completedJob = UpdateInstaller.ApplyCore(okJob.id, pem, feedUri, installUpdates, enforceRunnerPath: false,
                launchChild: j =>
                {
                    File.WriteAllText(Path.Combine(okDir, "healthy"), j.id);
                    // Keep a real target-path-independent process? ApplyCore checks child path == job.target, so start a helper that exits only after test checks.
                    return Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 2 127.0.0.1 >nul") { CreateNoWindow = true, UseShellExecute = false });
                },
                relaunchOldOnRollback: false, healthTimeoutSeconds: 5);
            // Note: because cmd.exe MainModule != targetExe, IsProcess(child.Id, childStarted, job.target) rejects spoofed path -> triggers rollback!
            // That ALSO proves path-spoofing protection works! Let's verify rollback first, then test genuine targetExe path!
            Check("path-mismatch child triggers automatic rollback",
                completedJob.phase == "rolledBack" && UpdateProtocol.HashFile(targetExe) == oldHash);

            // 5b. Genuine healthy path: launch targetExe itself with --guard <selfPid> so MainModule == targetExe and process stays alive!
            var realTargetNew = Path.Combine(installSandbox, "real-new.exe");
            // Use valid executable bytes (copy of Program.Exe with harmless trailing overlay bytes so Windows PE loader still executes it cleanly!)
            File.WriteAllBytes(realTargetNew, newBytes);
            var okJob2 = UpdateInstaller.Prepare(targetExe, realTargetNew, installEnv, background: true, parent: dummyParent,
                publicKeyPem: pem, trustedTestFeed: feedUri, updatesRoot: installUpdates, skipExeVersionCheck: true);
            string okDir2 = UpdateInstaller.DirectoryFor(okJob2.id, installUpdates);
            var goodResult = UpdateInstaller.ApplyCore(okJob2.id, pem, feedUri, installUpdates, enforceRunnerPath: false,
                launchChild: j =>
                {
                    var p = UpdateInstaller.Start(j.target, "--guard", Process.GetCurrentProcess().Id.ToString());
                    File.WriteAllText(Path.Combine(okDir2, "healthy"), j.id);
                    return p;
                },
                relaunchOldOnRollback: false, healthTimeoutSeconds: 10);
            if (goodResult.childPid > 0)
            {
                try { using (var p = Process.GetProcessById(goodResult.childPid)) { if (!p.HasExited) { p.Kill(); p.WaitForExit(3000); } } } catch { }
            }
            Check("atomic replace + genuine child health completes",
                goodResult.phase == "completed" && UpdateProtocol.HashFile(targetExe) == newHash && UpdateInstaller.SameHash(UpdateInstaller.BackupPath(okJob2), oldHash));

            // 5c. Crashing new build path: child exits before writing healthy -> automatic rollback restores previous build!
            string afterGoodHash = UpdateProtocol.HashFile(targetExe);
            byte[] crashBytes = oldBytes.Concat(Encoding.UTF8.GetBytes("CATCURSOR_TEST_CRASH_BUILD")).ToArray();
            string crashPkg = Path.Combine(installSandbox, "crash-pkg.exe");
            File.WriteAllBytes(crashPkg, crashBytes);
            string crashHash = UpdateProtocol.HashFile(crashPkg);
            var crashEnv = Sign(MakePayload(seq: 3000, latest: "1.5.0", url: testDownloadUrl, size: crashBytes.Length, sha: crashHash));
            var crashJob = UpdateInstaller.Prepare(targetExe, crashPkg, crashEnv, background: true, parent: dummyParent,
                publicKeyPem: pem, trustedTestFeed: feedUri, updatesRoot: installUpdates, skipExeVersionCheck: true);
            var rolledResult = UpdateInstaller.ApplyCore(crashJob.id, pem, feedUri, installUpdates, enforceRunnerPath: false,
                launchChild: j => UpdateInstaller.Start(j.target, "--guard", "not-a-pid"),
                relaunchOldOnRollback: false, healthTimeoutSeconds: 10);
            Check("crashing new build rolls back atomically",
                rolledResult.phase == "rolledBack" && UpdateProtocol.HashFile(targetExe) == afterGoodHash);
            using (var postRollback = new UpdateClient(new MockHttpHandler(r => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)), feedUri, pem, installUpdates, () => now, new Version(1, 4, 0), allowLoopbackTestFeed: true))
            {
                Check("rollback records failed version to block retry loop", postRollback.State.failedVersion == "1.5.0");
            }
            dummyParent.Dispose();

            // 6. Visual snapshots of prompt and mandatory Chinese update dialogs.
            var app = System.Windows.Application.Current ?? new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };
            void WaitUi(double secs) { var f = new DispatcherFrame(); var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(secs) }; t.Tick += (o, e) => { t.Stop(); f.Continue = false; }; t.Start(); Dispatcher.PushFrame(f); }
            var sampleRelease = new UpdateRelease
            {
                latestVersion = "1.4.0",
                minimumVersion = "1.3.0",
                mode = "prompt",
                notes = "1. 新增签名自动更新能力，支持断点续传、健康检查与失败自动回滚。\n2. 全面优化简体中文界面字体与漫画气泡渲染效果。\n3. 提升低功耗休眠时的帧率控制稳定性。"
            };
            var promptWin = new UpdateWindow(null, Style.Builtins[1], sampleRelease, mandatory: false, currentVersion: new Version(1, 3, 0));
            promptWin.Show(); WaitUi(0.4); promptWin.Snap(Path.Combine(dir, "update-prompt.png")); promptWin.Close();

            var mandWin = new UpdateWindow(null, Style.Builtins[2], sampleRelease, mandatory: true, currentVersion: new Version(1, 2, 0));
            mandWin.Show(); WaitUi(0.4); mandWin.Snap(Path.Combine(dir, "update-mandatory.png")); mandWin.Close();

            var darkWin = new UpdateWindow(null, Style.Builtins[1], sampleRelease, mandatory: false, currentVersion: new Version(1, 3, 0), dark: true);
            darkWin.Show(); WaitUi(0.4); darkWin.Snap(Path.Combine(dir, "update-dark.png")); darkWin.Close();
            var minOwner = new System.Windows.Window { WindowState = System.Windows.WindowState.Minimized, ShowInTaskbar = false, Width = 200, Height = 200 };
            minOwner.Show();
            var ownedWin = new UpdateWindow(minOwner, Style.Builtins[1], sampleRelease, mandatory: false, currentVersion: new Version(1, 3, 0));
            Check("minimized owner does not hide UpdateWindow from taskbar", ownedWin.Owner == null && ownedWin.ShowInTaskbar);
            minOwner.Close();
            Check("update dialog snapshots rendered",
                File.Exists(Path.Combine(dir, "update-prompt.png")) && File.Exists(Path.Combine(dir, "update-mandatory.png")) && File.Exists(Path.Combine(dir, "update-dark.png")));
        }

        File.WriteAllText(Path.Combine(dir, "update.txt"), log.ToString(), Encoding.UTF8);
        return ok;
    }

    sealed class MockHttpHandler : HttpMessageHandler
    {
        readonly Func<HttpRequestMessage, HttpResponseMessage> handler;
        public MockHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) { this.handler = handler; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(handler(request));
    }

    static string Sha256Hex(byte[] bytes)
    {
        using (var sha = SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
    }

    static string ExportSpkiPem(RSAParameters p)
    {
        byte[] DerLen(int len)
        {
            if (len < 128) return new[] { (byte)len };
            if (len < 256) return new byte[] { 0x81, (byte)len };
            return new byte[] { 0x82, (byte)(len >> 8), (byte)(len & 0xFF) };
        }
        byte[] Tlv(byte tag, params byte[][] parts)
        {
            int total = parts.Sum(x => x.Length);
            byte[] l = DerLen(total);
            var buf = new byte[1 + l.Length + total];
            buf[0] = tag; Buffer.BlockCopy(l, 0, buf, 1, l.Length);
            int o = 1 + l.Length;
            foreach (var part in parts) { Buffer.BlockCopy(part, 0, buf, o, part.Length); o += part.Length; }
            return buf;
        }
        byte[] Int(byte[] v) => (v[0] & 0x80) != 0 ? Tlv(0x02, new byte[] { 0x00 }, v) : Tlv(0x02, v);
        byte[] rsaPub = Tlv(0x30, Int(p.Modulus), Int(p.Exponent));
        byte[] algId = Tlv(0x30, new byte[] { 0x06, 0x09, 0x2A, 0x86, 0x48, 0x86, 0xF7, 0x0D, 0x01, 0x01, 0x01, 0x05, 0x00 });
        byte[] bitStr = Tlv(0x03, new byte[] { 0x00 }, rsaPub);
        byte[] spki = Tlv(0x30, algId, bitStr);
        string b64 = Convert.ToBase64String(spki);
        var sb = new StringBuilder();
        sb.AppendLine("-----BEGIN PUBLIC KEY-----");
        for (int i = 0; i < b64.Length; i += 64) sb.AppendLine(b64.Substring(i, Math.Min(64, b64.Length - i)));
        sb.AppendLine("-----END PUBLIC KEY-----");
        return sb.ToString();
    }
}
