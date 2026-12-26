using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Web.Script.Serialization;
using Microsoft.Win32;

static class Store
{
    /// Tests set CATCURSOR_DIR and get their own settings, so they never touch the real ones.
    public static readonly string Folder = Environment.GetEnvironmentVariable("CATCURSOR_DIR") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Cat Cursor");
    static Store() { try { Directory.CreateDirectory(Folder); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } }
    public static void Write(string name, object o)
    {
        Directory.CreateDirectory(Folder);
        string p = Path.Combine(Folder, name), t = p + ".new";
        File.WriteAllText(t, new JavaScriptSerializer().Serialize(o));
        if (File.Exists(p)) File.Replace(t, p, null); else File.Move(t, p);
    }
}

sealed class Settings
{
    public string selected = "midnight", theme = "light";
    public bool enabled = true, hidePointer = true, showDot = true, hideTyping = true, naps = true, sounds = true, autoCheckUpdates = true;
    public double size = 72, opacity = 1, soundVolume = 0.5;
}

sealed class Model : IDisposable
{
    public Settings set = new Settings();
    public readonly List<Style> custom = new List<Style>();
    volatile Style now = Style.Builtins[0];
    public Style Current => now;                    // the cat's thread reads this, so a style is replaced, never changed in place
    public event Action Changed;                    // the style, or the list of styles
    public event Action Toggled;
    public event Action ThemeChanged;
    readonly object timerGate = new object();
    Timer saving;

    static double ClampFinite(double v, double lo, double hi, double fallback) =>
        double.IsNaN(v) || double.IsInfinity(v) ? fallback : Math.Max(lo, Math.Min(hi, v));

    public Model()
    {
        var js = new JavaScriptSerializer(); string s = Path.Combine(Store.Folder, "settings.json"), l = Path.Combine(Store.Folder, "styles.json");
        try { if (File.Exists(s)) set = js.Deserialize<Settings>(File.ReadAllText(s)) ?? set; }
        catch (Exception e) when (!(e is OutOfMemoryException)) { set = new Settings(); }
        set.size = ClampFinite(set.size, 36, 150, 72);
        set.opacity = ClampFinite(set.opacity, 0.3, 1, 1);
        set.soundVolume = ClampFinite(set.soundVolume, 0.05, 1, 0.5);
        if (string.IsNullOrEmpty(set.selected)) set.selected = "midnight";
        if (set.theme != "light" && set.theme != "dark" && set.theme != "system") set.theme = "light";
        try
        {
            if (File.Exists(l))
            {
                var raw = js.Deserialize<List<Dictionary<string, object>>>(File.ReadAllText(l));
                if (raw != null)
                {
                    foreach (var item in raw)
                    {
                        var parsed = Style.FromJson(item);
                        if (parsed != null && !parsed.IsBuiltin && !custom.Any(x => x.id == parsed.id)) custom.Add(parsed);
                    }
                }
            }
        }
        catch (Exception e) when (!(e is OutOfMemoryException))
        {
            custom.Clear();
            try { File.Copy(l, Path.Combine(Store.Folder, "styles-unreadable-" + DateTime.Now.ToString("yyyyMMddHHmmss") + ".json")); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }
        }
        now = Find();
    }
    public Style[] CustomSnapshot() { lock (custom) return custom.ToArray(); }
    Style Find() { lock (custom) return custom.Concat(Style.Builtins).FirstOrDefault(x => x.id == set.selected) ?? Style.Builtins[0]; }
    public IEnumerable<Style> All => Style.Builtins.Concat(CustomSnapshot());
    void Touch() { now = Find(); SaveSoon(); Changed?.Invoke(); }
    public void Select(string id) { set.selected = id; Touch(); }

    void PruneImageIfUnused(string imageFile)
    {
        if (string.IsNullOrWhiteSpace(imageFile)) return;
        string name = Path.GetFileName(imageFile);
        bool used;
        lock (custom) used = custom.Any(x => string.Equals(Path.GetFileName(x.imageFile ?? ""), name, StringComparison.OrdinalIgnoreCase));
        if (used) return;
        try { string p = Path.Combine(Store.Folder, name); if (File.Exists(p)) File.Delete(p); }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
    }

    /// Changing a built-in style makes a copy first, so the originals always stay.
    public void Edit(Action<Style> change)
    {
        string droppedImage = null;
        lock (custom)
        {
            var old = now; var s = old.Copy(); change(s); s.Sanitize();
            if (s.Key == old.Key) return;
            if (old.IsBuiltin)
            {
                s.id = NewId(); if (s.name == old.name) s.name = "我的" + old.name;
                custom.Add(s); set.selected = s.id;
            }
            else
            {
                int i = custom.FindIndex(x => x.id == s.id); if (i < 0) return;
                if (old.imageFile != s.imageFile) droppedImage = old.imageFile;
                custom[i] = s;
            }
        }
        PruneImageIfUnused(droppedImage);
        Touch();
    }
    static string NewId() => Guid.NewGuid().ToString().ToUpperInvariant();
    public void Add(Style s)
    {
        if (s == null) return;
        s = s.Copy().Sanitize();
        if (s.IsBuiltin) s.id = NewId();
        lock (custom) { custom.RemoveAll(x => x.id == s.id); custom.Add(s); }
        Select(s.id);
    }
    public void Duplicate()
    {
        var s = now.Copy(); s.id = NewId();
        string baseName = s.name;
        while (baseName.StartsWith("我的") || baseName.StartsWith("My ")) baseName = baseName.StartsWith("我的") ? baseName.Substring(2) : baseName.Substring(3);
        s.name = "我的" + baseName;
        Add(s);
    }
    public void Remove(Style s)
    {
        if (s == null) return;
        lock (custom) custom.RemoveAll(x => x.id == s.id);
        if (set.selected == s.id) set.selected = "midnight";
        PruneImageIfUnused(s.imageFile);
        Touch();
    }
    public void UsePicture(string file)
    {
        Directory.CreateDirectory(Store.Folder);
        string n = NewId() + Path.GetExtension(file);
        File.Copy(file, Path.Combine(Store.Folder, n));
        Edit(s => { s.animal = Animal.picture; s.imageFile = n; });
    }

    public void Toggle(bool on) { if (set.enabled == on) return; set.enabled = on; SaveSoon(); Toggled?.Invoke(); }
    public void SetTheme(string theme)
    {
        if (theme != "light" && theme != "dark" && theme != "system") theme = "light";
        if (set.theme == theme) return;
        set.theme = theme; SaveSoon(); ThemeChanged?.Invoke();
    }
    public void Sound(Act a) { if (set.sounds) Sounds.Play(a, now.animal, set.soundVolume); }

    public void SaveSoon()
    {
        lock (timerGate)
        {
            if (saving == null) saving = new Timer(_ => Save());
            saving.Change(400, Timeout.Infinite);
        }
    }
    public void Save()
    {
        Settings settingsSnapshot;
        Dictionary<string, object>[] stylesSnapshot;
        lock (custom)
        {
            settingsSnapshot = new Settings
            {
                selected = set.selected, theme = set.theme, enabled = set.enabled,
                hidePointer = set.hidePointer, showDot = set.showDot, hideTyping = set.hideTyping,
                naps = set.naps, sounds = set.sounds, autoCheckUpdates = set.autoCheckUpdates,
                size = ClampFinite(set.size, 36, 150, 72),
                opacity = ClampFinite(set.opacity, 0.3, 1, 1),
                soundVolume = ClampFinite(set.soundVolume, 0.05, 1, 0.5)
            };
            stylesSnapshot = custom.ToArray().Select(s => s.ToJson()).ToArray();
        }
        try { Store.Write("settings.json", settingsSnapshot); Store.Write("styles.json", stylesSnapshot); }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }        // disk full or locked: try again at the next change
    }

    public void Dispose()
    {
        lock (timerGate) { saving?.Dispose(); saving = null; }
    }

    const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public bool AtLogin
    {
        get
        {
            try { using (var k = Registry.CurrentUser.OpenSubKey(Run)) return k?.GetValue("Cat Cursor") is string s && s.IndexOf(Program.Exe, StringComparison.OrdinalIgnoreCase) >= 0; }
            catch (Exception e) when (e is UnauthorizedAccessException || e is System.Security.SecurityException) { return false; }
        }
        set
        {
            using (var k = Registry.CurrentUser.CreateSubKey(Run))
            {
                if (k == null) throw new UnauthorizedAccessException("无法打开开机启动注册表项");
                if (value) k.SetValue("Cat Cursor", "\"" + Program.Exe + "\" --background");
                else k.DeleteValue("Cat Cursor", false);
            }
        }
    }
}
