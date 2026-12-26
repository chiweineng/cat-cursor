using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;

/// Short sounds for what the cat does. The files are made by promo/sound.py and live inside the .exe.
static class Sounds
{
    public static readonly string[] Names = new[] { "tap", "tap2", "roll", "purr", "fall" }.Concat(Enum.GetNames(typeof(Animal)).Select(a => "voice-" + a)).ToArray();
    static string Name(Act a, Animal n)
    {
        switch (a)
        {
            case Act.leftPaw: case Act.bothPaws: return "tap";
            case Act.rightPaw: return "tap2";
            case Act.roll: case Act.purr: case Act.fall: return a.ToString();
            case Act.meow: return "voice-" + n;
            default: return null;
        }
    }
    [StructLayout(LayoutKind.Sequential, Pack = 2)] struct Format { public ushort tag, channels; public uint rate, bytes; public ushort align, bits, extra; }
    [StructLayout(LayoutKind.Sequential)] struct Header { public IntPtr data; public uint length, recorded; public IntPtr user; public uint flags, loops; public IntPtr next, reserved; }
    [DllImport("winmm.dll")] static extern int waveOutOpen(out IntPtr h, int device, ref Format f, IntPtr cb, IntPtr inst, int flags);
    [DllImport("winmm.dll")] static extern int waveOutPrepareHeader(IntPtr h, IntPtr hdr, int size);
    [DllImport("winmm.dll")] static extern int waveOutUnprepareHeader(IntPtr h, IntPtr hdr, int size);
    [DllImport("winmm.dll")] static extern int waveOutWrite(IntPtr h, IntPtr hdr, int size);
    [DllImport("winmm.dll")] static extern int waveOutReset(IntPtr h);
    [DllImport("winmm.dll")] static extern int waveOutClose(IntPtr h);

    sealed class Wave { public Format f; public short[] samples; }
    static readonly Dictionary<string, Wave> cache = new Dictionary<string, Wave>();
    static readonly Dictionary<string, long> began = new Dictionary<string, long>();
    static int playing;

    static Wave Load(string n)
    {
        lock (cache)
        {
            if (cache.TryGetValue(n, out var hit)) return hit;
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(n + ".wav") ?? throw new FileNotFoundException(n))
            using (var r = new BinaryReader(stream))
            {
                var w = new Wave(); r.ReadBytes(12);
                while (w.samples == null && stream.Position + 8 <= stream.Length)
                {
                    string id = new string(r.ReadChars(4)); int size = r.ReadInt32();
                    if (size < 0 || stream.Position + size > stream.Length) throw new InvalidDataException("Invalid WAV chunk: " + n);
                    if (id == "fmt ")
                    {
                        if (size < 16) throw new InvalidDataException("Truncated WAV fmt: " + n);
                        w.f = new Format { tag = r.ReadUInt16(), channels = r.ReadUInt16(), rate = r.ReadUInt32(), bytes = r.ReadUInt32(), align = r.ReadUInt16(), bits = r.ReadUInt16() };
                        if (size > 16) r.ReadBytes(size - 16);
                    }
                    else if (id == "data")
                    {
                        var b = r.ReadBytes(size);
                        w.samples = new short[b.Length / 2];
                        Buffer.BlockCopy(b, 0, w.samples, 0, w.samples.Length * 2);
                    }
                    else r.ReadBytes(size);
                    if ((size & 1) != 0 && stream.Position < stream.Length) r.ReadByte();
                }
                if (w.samples == null || w.f.channels == 0 || w.f.rate == 0) throw new InvalidDataException("Incomplete WAV: " + n);
                return cache[n] = w;
            }
        }
    }
    public static void Play(Act a, Animal animal, double volume)
    {
        var n = Name(a, animal); if (n == null) return;
        if (double.IsNaN(volume) || double.IsInfinity(volume)) volume = 0.5;
        volume = Math.Max(0, Math.Min(1, volume));
        if (volume <= 0.001) return;
        long now = Stopwatch.GetTimestamp();
        double cooldown = n.StartsWith("tap") ? 0.05 : 0.45;
        lock (began)    // holding a volume key or rapid clicking must not stutter/clip
        {
            if (began.TryGetValue(n, out var t) && (double)(now - t) / Stopwatch.Frequency < cooldown) return;
            if (playing >= 6) return;
            began[n] = now; playing++;
        }
        ThreadPool.QueueUserWorkItem(_ => { try { Out(n, volume); } catch (Exception) { } finally { lock (began) playing--; } });      // waking the speakers must never stall or crash the cat
    }
    static bool Out(string n, double volume)
    {
        var w = Load(n); var f = w.f;
        var s = Array.ConvertAll(w.samples, x => (short)Math.Max(short.MinValue, Math.Min(short.MaxValue, Math.Round(x * volume))));
        if (waveOutOpen(out var h, -1, ref f, IntPtr.Zero, IntPtr.Zero, 0) != 0 || h == IntPtr.Zero) return false;      // no speakers
        GCHandle pin = default; IntPtr hdr = IntPtr.Zero; bool prepared = false; int size = Marshal.SizeOf(typeof(Header));
        try
        {
            pin = GCHandle.Alloc(s, GCHandleType.Pinned);
            hdr = Marshal.AllocHGlobal(size);
            Marshal.StructureToPtr(new Header { data = pin.AddrOfPinnedObject(), length = (uint)s.Length * 2 }, hdr, false);
            if (waveOutPrepareHeader(h, hdr, size) != 0) return false;
            prepared = true;
            if (waveOutWrite(h, hdr, size) != 0) return false;
            double maxSecs = (double)s.Length / f.channels / f.rate + 2.0;
            var sw = Stopwatch.StartNew();
            while ((((Header)Marshal.PtrToStructure(hdr, typeof(Header))).flags & 1) == 0 && sw.Elapsed.TotalSeconds < maxSecs) Thread.Sleep(15);
            return true;
        }
        finally
        {
            waveOutReset(h);
            bool safeToFree = true;
            if (prepared && hdr != IntPtr.Zero)
            {
                int unprep = waveOutUnprepareHeader(h, hdr, size);
                if (unprep == 33) { Thread.Sleep(25); waveOutReset(h); unprep = waveOutUnprepareHeader(h, hdr, size); }
                safeToFree = unprep == 0;
            }
            int closed = waveOutClose(h);
            if (safeToFree || closed == 0)
            {
                if (pin.IsAllocated) pin.Free();
                if (hdr != IntPtr.Zero) Marshal.FreeHGlobal(hdr);
            }
        }
    }
    /// For the tests: the sounds that are missing or empty.
    public static string[] Broken() => Names.Where(n => { try { var w = Load(n); return w.samples.Length < 1000 || w.f.bits != 16; } catch (Exception) { return true; } }).ToArray();
}
