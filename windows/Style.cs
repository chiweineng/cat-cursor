using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;

// Member names match the Mac app's styles.json, so styles can be shared between the two.
enum Animal { cat, fox, bunny, bear, dog, picture }
enum Pattern { solid, tabby, tuxedo, patches, points, spots }
enum Accessory { none, collar, bow, santa }

/// Everything that makes one character look different from another. Colours are "RRGGBB".
sealed class Style
{
    public string id = Guid.NewGuid().ToString().ToUpperInvariant(), name = "小黑";
    public Animal animal = Animal.cat;
    public Pattern pattern = Pattern.solid;
    public string fur = "050505", fur2 = "2A2A2A", eye = "E5B437", pupil = "050505";
    public float pupilSize = 0.68f, eyeSize = 1;
    public string outline = "FAFAF7";
    public float outlineWidth = 1;
    public string inner = "161616";
    public bool nose = false;
    public string accent = "E5B437";
    public Accessory accessory = Accessory.none;
    public string accessoryColor = "D8392F";
    public float chub = 1, head = 1, ears = 1, tail = 1, fluff = 1;
    public string word = "喵！", emoji = "\U0001F438", imageFile = null;

    public static readonly string[] AnimalLabels = { "猫咪", "狐狸", "小兔", "小熊", "小狗", "图片 / 表情" };
    public static readonly string[] PatternLabels = { "纯色", "虎斑条纹", "燕尾服", "拼色斑块", "重点色", "波点斑纹" };
    public static readonly string[] AccessoryLabels = { "无", "铃铛项圈", "蝴蝶结", "圣诞帽" };
    public static string Word(Animal a) => new[] { "喵！", "嘤！", "吱！", "吼！", "汪！", "嘿！" }[(int)a];

    public static readonly Style[] Builtins = {
        new Style { id = "midnight" },
        new Style { id = "marmalade", name = "橘猫", pattern = Pattern.tabby, fur = "F08C2E", fur2 = "B9531A", eye = "FFFFFF", pupil = "1A1210", pupilSize = 0.84f, inner = "F6B07A" },
        new Style { id = "tuxedo", name = "警长猫", pattern = Pattern.tuxedo, fur = "17181C", fur2 = "FBFAF6", eye = "8CCB5E", pupil = "0B0B0B", pupilSize = 0.7f, outline = "D9DCE3", inner = "E9A7A7", nose = true, accessory = Accessory.bow },
        new Style { id = "calico", name = "三花", pattern = Pattern.patches, fur = "FBF5EA", fur2 = "E58A3A", eye = "5B9E6B", pupil = "171310", pupilSize = 0.74f, outline = "C9BBA6", inner = "F2B6AC", nose = true },
        new Style { id = "siamese", name = "暹罗", pattern = Pattern.points, fur = "EFE2CC", fur2 = "4A382F", eye = "6FB6E8", pupil = "14202B", pupilSize = 0.62f, inner = "6B5145" },
        new Style { id = "smoke", name = "烟灰", pattern = Pattern.tabby, fur = "8E97A3", fur2 = "59626F", eye = "F2D24B", pupil = "15181C", pupilSize = 0.66f, inner = "C8A3A6", nose = true, accessory = Accessory.collar, chub = 1.1f },
        new Style { id = "fox", name = "小狐狸", animal = Animal.fox, pattern = Pattern.tuxedo, fur = "E2642B", fur2 = "FFF6EA", eye = "2A1712", pupil = "1A0E0A", pupilSize = 0.9f, eyeSize = 0.85f, inner = "3A2019", nose = true, ears = 1.05f, tail = 1.05f, fluff = 2.6f, word = "嘤！" },
        new Style { id = "bunny", name = "小白兔", animal = Animal.bunny, fur = "FFF9F3", fur2 = "F3DCD3", eye = "3A2B2B", pupil = "241919", pupilSize = 0.9f, outline = "D9C6BF", inner = "F6B8BE", nose = true, accent = "F08CA0", word = "吱！" },
        new Style { id = "bear", name = "小棕熊", animal = Animal.bear, fur = "8A5A3A", fur2 = "D9B48C", eye = "20130C", pupil = "160C07", pupilSize = 0.9f, eyeSize = 0.8f, inner = "D9B48C", nose = true, chub = 1.18f, word = "吼！" },
        new Style { id = "puppy", name = "小奶狗", animal = Animal.dog, pattern = Pattern.patches, fur = "FFF4E2", fur2 = "A86A3D", eye = "2A1B12", pupil = "1B110B", pupilSize = 0.9f, outline = "CDB79C", inner = "A86A3D", nose = true, accessory = Accessory.collar, accessoryColor = "3E8EDE", word = "汪！" },
        new Style { id = "santa", name = "圣诞喵", accessory = Accessory.santa },
        new Style { id = "frog", name = "表情贴纸", animal = Animal.picture, word = "呱！" },
    };
    public bool IsBuiltin => Builtins.Any(b => b.id == id);
    public Style Copy() => (Style)MemberwiseClone();

    static readonly FieldInfo[] Fields = typeof(Style).GetFields(BindingFlags.Public | BindingFlags.Instance);
    /// Every setting in one string: used to compare styles and to name cached pictures.
    public string Key => string.Join("|", Fields.Select(f => Convert.ToString(f.GetValue(this), System.Globalization.CultureInfo.InvariantCulture)));

    public Dictionary<string, object> ToJson()
    {
        var d = new Dictionary<string, object>();
        foreach (var f in Fields)
        {
            var v = f.GetValue(this);
            if (v == null) continue;
            d[f.Name] = v is Pattern p ? (int)p : v is Enum ? v.ToString() : v;
        }
        return d;
    }
    static bool TryParseEnum(Type enumType, object v, out object parsed)
    {
        parsed = null;
        if (v is int || v is long || v is short || v is byte || v is decimal || v is double || v is float)
        {
            try
            {
                int n = Convert.ToInt32(v, CultureInfo.InvariantCulture);
                object e = Enum.ToObject(enumType, n);
                if (Enum.IsDefined(enumType, e)) { parsed = e; return true; }
            }
            catch { }
            return false;
        }
        string raw = Convert.ToString(v, CultureInfo.InvariantCulture);
        if (string.IsNullOrWhiteSpace(raw)) return false;
        if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int num))
        {
            object e = Enum.ToObject(enumType, num);
            if (Enum.IsDefined(enumType, e)) { parsed = e; return true; }
        }
        foreach (string name in Enum.GetNames(enumType))
            if (string.Equals(name, raw, StringComparison.OrdinalIgnoreCase)) { parsed = Enum.Parse(enumType, name); return true; }
        return false;
    }

    static float ClampFloat(float v, float lo, float hi, float fallback) =>
        float.IsNaN(v) || float.IsInfinity(v) ? fallback : Math.Max(lo, Math.Min(hi, v));

    static string CleanHex(string hex, string fallback) =>
        !string.IsNullOrEmpty(hex) && hex.Length == 6 && int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out _) ? hex : fallback;

    public Style Sanitize()
    {
        if (string.IsNullOrWhiteSpace(id)) id = Guid.NewGuid().ToString().ToUpperInvariant();
        if (name == null) name = "小黑";
        if (!Enum.IsDefined(typeof(Animal), animal)) animal = Animal.cat;
        if (!Enum.IsDefined(typeof(Pattern), pattern)) pattern = Pattern.solid;
        if (!Enum.IsDefined(typeof(Accessory), accessory)) accessory = Accessory.none;
        fur = CleanHex(fur, "050505");
        fur2 = CleanHex(fur2, "2A2A2A");
        eye = CleanHex(eye, "E5B437");
        pupil = CleanHex(pupil, "050505");
        outline = CleanHex(outline, "FAFAF7");
        inner = CleanHex(inner, "161616");
        accent = CleanHex(accent, "E5B437");
        accessoryColor = CleanHex(accessoryColor, "D8392F");
        pupilSize = ClampFloat(pupilSize, 0.15f, 1.0f, 0.68f);
        eyeSize = ClampFloat(eyeSize, 0.4f, 1.8f, 1f);
        outlineWidth = ClampFloat(outlineWidth, 0f, 3f, 1f);
        chub = ClampFloat(chub, 0.6f, 1.8f, 1f);
        head = ClampFloat(head, 0.6f, 1.8f, 1f);
        ears = ClampFloat(ears, 0.3f, 2.0f, 1f);
        tail = ClampFloat(tail, 0.2f, 2.0f, 1f);
        fluff = ClampFloat(fluff, 0.4f, 3.5f, 1f);
        if (word == null) word = Word(animal);
        if (emoji == null) emoji = "\U0001F438";
        if (string.IsNullOrWhiteSpace(imageFile)) imageFile = null;
        else imageFile = Path.GetFileName(imageFile);
        return this;
    }

    public static Style FromJson(IDictionary<string, object> d)
    {
        if (d == null) return null;
        var s = new Style();
        foreach (var f in Fields)
        {
            if (!d.TryGetValue(f.Name, out var v) || v == null) continue;
            try
            {
                if (f.FieldType.IsEnum) { if (TryParseEnum(f.FieldType, v, out var e)) f.SetValue(s, e); }
                else if (f.FieldType == typeof(float)) { var x = Convert.ToSingle(v, CultureInfo.InvariantCulture); if (!float.IsNaN(x) && !float.IsInfinity(x)) f.SetValue(s, x); }
                else f.SetValue(s, Convert.ChangeType(v, f.FieldType, CultureInfo.InvariantCulture));
            }
            catch (Exception e) when (e is FormatException || e is InvalidCastException || e is OverflowException || e is ArgumentException) { }
        }
        return s.Sanitize();
    }

    static readonly Random R = new Random();
    static double In(double a, double b) => a + (b - a) * R.NextDouble();
    static T Pick<T>(params T[] l) => l[R.Next(l.Length)];
    public static Style Surprise()
    {
        var s = new Style { name = Pick("小饼干", "像素", "麻薯", "面条", "华夫饼", "小酸瓜", "彗星", "橄榄", "豆腐", "皮皮"), animal = Pick(Animal.cat, Animal.cat, Animal.cat, Animal.fox, Animal.bunny, Animal.bear, Animal.dog) };
        s.word = Word(s.animal); s.pattern = (Pattern)R.Next(6);
        double h = In(0, 1); bool dark = R.Next(2) == 0;
        s.fur = Hsb(h, In(0.15, 0.7), dark ? In(0.1, 0.35) : In(0.75, 1));
        s.fur2 = Hsb(h + In(-0.08, 0.08), In(0.2, 0.7), dark ? In(0.6, 1) : In(0.3, 0.6));
        s.eye = Hsb(h + 0.5, 0.65, 0.95); s.pupil = "101010"; s.pupilSize = (float)In(0.6, 0.85);
        s.inner = Hsb(0.98, 0.3, 0.92); s.nose = R.Next(2) == 0; s.accent = s.eye;
        s.accessory = (Accessory)R.Next(4); s.accessoryColor = Hsb(h + 0.35, 0.75, 0.85);
        s.chub = (float)In(0.88, 1.22); s.head = (float)In(0.9, 1.15); s.ears = (float)In(0.8, 1.25); s.tail = (float)In(0.7, 1.2);
        s.fluff = s.animal == Animal.fox ? 2.4f : (float)In(0.9, 1.9);
        return s;
    }
    static string Hsb(double h, double s, double b)
    {
        h = (h - Math.Floor(h)) * 6;
        double F(double n) { double k = (n + h) % 6; return b - b * s * Math.Max(0, Math.Min(Math.Min(k, 4 - k), 1)); }
        return Hex((int)Math.Round(F(5) * 255), (int)Math.Round(F(3) * 255), (int)Math.Round(F(1) * 255));
    }
    public static string Hex(int r, int g, int b) => $"{r:X2}{g:X2}{b:X2}";
    public static Color Rgb(string hex, double alpha = 1)
    {
        int.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out var v);
        return Color.FromArgb((int)(Math.Max(0, Math.Min(1, alpha)) * 255), v >> 16 & 255, v >> 8 & 255, v & 255);
    }
    public static V4 Vec(string hex) { var c = Rgb(hex); return new V4(c.R / 255f, c.G / 255f, c.B / 255f, 1); }
}
