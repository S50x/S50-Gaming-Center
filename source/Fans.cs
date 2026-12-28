// S50 Gaming Center - fan control engine + auto silent mode.
// Runs on the sensor thread (the only thread that touches LibreHardwareMonitor).
// Safety rules, in order:
//   1. emergency: CPU >= 90°C or GPU >= 85°C -> every controlled fan 100 % until CPU < 85 and GPU < 80
//   2. floors: pump >= 50 %, pump and fans on one header >= 60 %, CPU fan >= 25 %, other fans >= 20 %, GPU fans >= 30 % (when we drive them)
//   3. on exit / crash / lost sensors: hand every fan back to the BIOS / driver (SetDefault)
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

class FanChannel
{
    public string Id, Name, Kind;          // kind: cpu | pump | aio (pump and fans on one header) | sys | gpu
    public object Control;                 // LibreHardwareMonitor IControl
    public double? Rpm, Pct;
    public double? Safe;                   // speed to leave behind when the device has no automatic mode; null = SetDefault
    public bool Locked;                    // another program drives it: only show it
}

class FanSettings
{
    public string Preset = "balanced";     // silent | balanced | performance | full | bios
    public Dictionary<string, Dictionary<string, object>> Channels = new Dictionary<string, Dictionary<string, object>>();
    public bool IdleSilent = true, NightSilent = false;
    public int IdleMinutes = 10;
    public string NightFrom = "00:00", NightTo = "08:00";

    public static volatile FanSettings Current = new FanSettings();

    public static FanSettings From(Dictionary<string, object> f)
    {
        var s = new FanSettings();
        if (f == null) return s;
        object v;
        if (f.TryGetValue("preset", out v) && v is string) s.Preset = (string)v;
        if (f.TryGetValue("channels", out v) && v is Dictionary<string, object>)
            foreach (var kv in (Dictionary<string, object>)v)
                if (kv.Value is Dictionary<string, object>) s.Channels[kv.Key] = new Dictionary<string, object>((Dictionary<string, object>)kv.Value);   // a copy: the page changes the original
        if (f.TryGetValue("silent", out v) && v is Dictionary<string, object>)
        {
            var q = (Dictionary<string, object>)v;
            if (q.TryGetValue("idle", out v) && v is bool) s.IdleSilent = (bool)v;
            if (q.TryGetValue("night", out v) && v is bool) s.NightSilent = (bool)v;
            s.IdleMinutes = (int)Math.Max(1, Math.Min(120, Js.Num(q, "idleMin") ?? 10));
            if (q.TryGetValue("from", out v) && v is string) s.NightFrom = (string)v;
            if (q.TryGetValue("to", out v) && v is string) s.NightTo = (string)v;
        }
        return s;
    }
}

class FanEngine
{
    // temperature -> % curves per preset
    static readonly Dictionary<string, double[][]> CpuCurves = new Dictionary<string, double[][]> {
        { "silent",      new[] { new[] {40.0, 25}, new[] {60.0, 35}, new[] {75.0, 55}, new[] {85.0, 100} } },
        { "balanced",    new[] { new[] {40.0, 30}, new[] {60.0, 45}, new[] {75.0, 70}, new[] {85.0, 100} } },
        { "performance", new[] { new[] {40.0, 45}, new[] {60.0, 65}, new[] {72.0, 90}, new[] {80.0, 100} } } };
    static readonly Dictionary<string, double[][]> SysCurves = new Dictionary<string, double[][]> {
        { "silent",      new[] { new[] {40.0, 20}, new[] {60.0, 30}, new[] {75.0, 50}, new[] {85.0, 80} } },
        { "balanced",    new[] { new[] {40.0, 30}, new[] {60.0, 45}, new[] {75.0, 65}, new[] {85.0, 100} } },
        { "performance", new[] { new[] {40.0, 45}, new[] {60.0, 60}, new[] {72.0, 85}, new[] {80.0, 100} } } };
    static readonly double[][] GpuPerfCurve = { new[] {40.0, 35}, new[] {60.0, 50}, new[] {70.0, 75}, new[] {80.0, 100} };
    static readonly Dictionary<string, double> PumpFixed = new Dictionary<string, double> {
        { "silent", 70 }, { "balanced", 85 }, { "performance", 100 }, { "full", 100 } };

    readonly Dictionary<string, double> applied = new Dictionary<string, double>();   // id -> last % we set
    readonly Dictionary<string, FanChannel> controls = new Dictionary<string, FanChannel>();   // id -> channel we drive
    double cpuT = double.NaN, gpuT = double.NaN;
    bool emergency;
    int missing;

    public bool Emergency { get { return emergency; } }
    public bool Active { get { return controls.Count > 0; } }

    public static double Floor(string kind) { return kind == "aio" ? 60 : kind == "pump" ? 50 : kind == "cpu" ? 25 : kind == "gpu" ? 30 : 20; }

    public static double Interp(double[][] curve, double t)
    {
        if (double.IsNaN(t)) return curve[curve.Length - 1][1];
        if (t <= curve[0][0]) return curve[0][1];
        for (int i = 1; i < curve.Length; i++)
            if (t <= curve[i][0])
            {
                double a = curve[i - 1][0], b = curve[i][0], pa = curve[i - 1][1], pb = curve[i][1];
                return pa + (pb - pa) * (t - a) / Math.Max(0.1, b - a);
            }
        return curve[curve.Length - 1][1];
    }

    public static double[][] ParseCurve(object o)
    {
        var list = new List<double[]>();
        var e = o as IEnumerable;
        if (e != null)
            foreach (var p in e)
            {
                var pe = p as IEnumerable;
                if (pe == null) continue;
                double[] xy;
                try { xy = pe.Cast<object>().Select(Convert.ToDouble).ToArray(); } catch { return null; }
                if (xy.Length == 2 && !xy.Any(double.IsNaN)) list.Add(new[] { Math.Max(20, Math.Min(100, xy[0])), Math.Max(0, Math.Min(100, xy[1])) });
            }
        list.Sort((a, b) => a[0].CompareTo(b[0]));
        return list.Count >= 2 ? list.ToArray() : null;
    }

    // The board only knows the name of a header, not what is plugged into it, so the user can say what it is.
    // A pump or graphics card that was recognised stays one: its minimum must not be lost.
    public static string Role(string found, string chosen)
    {
        if (found == "gpu" || found == "pump") return found;
        return chosen == "cpu" || chosen == "pump" || chosen == "aio" || chosen == "sys" ? chosen : found;
    }

    // Returns what each channel is doing, for the UI.
    public List<object> Tick(HwReading hw, double? gpuTemp, string preset, bool silent, FanSettings s)
    {
        var ui = new List<object>();
        if (hw == null || hw.Channels.Count == 0)
        {
            if (++missing >= 5) ReleaseAll();    // sensors gone for 5 s: give the fans back to the BIOS
            return ui;
        }
        missing = 0;
        double ct = hw.CpuTemp ?? double.NaN, gt = gpuTemp ?? double.NaN;
        // smooth the spiky CPU temperature so fans don't surge on every boost
        cpuT = double.IsNaN(cpuT) ? ct : double.IsNaN(ct) ? cpuT : cpuT * 0.7 + ct * 0.3;
        gpuT = double.IsNaN(gpuT) ? gt : double.IsNaN(gt) ? gpuT : gpuT * 0.7 + gt * 0.3;
        if (!emergency && (ct >= 90 || gt >= 85)) { emergency = true; Log.Write("fans: emergency (cpu " + ct + ", gpu " + gt + ")"); }
        else if (emergency && !(ct >= 85) && !(gt >= 80)) emergency = false;

        string eff = silent && preset != "bios" && preset != "full" ? "silent" : preset;
        foreach (var ch in hw.Channels)
        {
            Dictionary<string, object> cfg;
            s.Channels.TryGetValue(ch.Id, out cfg);
            string mode = Str(cfg, "mode", "profile"), found = ch.Kind;
            ch.Kind = Role(found, Str(cfg, "kind", "auto"));
            bool connected = ch.Kind == "gpu" || ch.Kind == "pump" || ch.Kind == "aio" || (ch.Rpm ?? 0) > 0;
            double? target = null;   // null = BIOS / driver decides

            if (ch.Locked) { controls.Remove(ch.Id); applied.Remove(ch.Id); }   // let go without a last word
            else if (connected)
            {
                if (emergency && (applied.ContainsKey(ch.Id) || mode != "bios")) target = 100;
                else if (mode == "fixed") target = Num(cfg, "fixed", 50);
                else if (mode == "curve")
                {
                    var curve = ParseCurve(cfg != null && cfg.ContainsKey("curve") ? cfg["curve"] : null) ?? CpuCurves["balanced"];
                    target = Interp(curve, Source(cfg, ch));
                }
                else if (mode == "profile") target = Profile(eff, ch);
                if (target.HasValue) target = Math.Max(Floor(ch.Kind), Math.Min(100, target.Value));
            }

            if (target.HasValue) Apply(ch, target.Value);
            else Release(ch.Id);

            double cur;
            ui.Add(new Dictionary<string, object> {
                { "id", ch.Id }, { "name", ch.Name }, { "kind", ch.Kind }, { "found", found }, { "connected", connected },
                { "rpm", ch.Rpm.HasValue ? (object)Math.Round(ch.Rpm.Value) : null },
                { "pct", ch.Pct.HasValue ? (object)Math.Round(ch.Pct.Value) : null },
                { "target", applied.TryGetValue(ch.Id, out cur) ? (object)Math.Round(cur) : null },
                { "mode", mode }, { "fixed", Num(cfg, "fixed", 50) }, { "source", Str(cfg, "source", "auto") },
                { "curve", cfg != null && cfg.ContainsKey("curve") ? cfg["curve"] : null },
                { "floor", Floor(ch.Kind) }, { "locked", ch.Locked } });
        }
        return ui;
    }

    double Source(Dictionary<string, object> cfg, FanChannel ch)
    {
        string src = Str(cfg, "source", "auto");
        if (src == "cpu") return cpuT;
        if (src == "gpu") return gpuT;
        if (src == "max") return Max(cpuT, gpuT);
        return ch.Kind == "gpu" ? gpuT : ch.Kind == "sys" ? Max(cpuT, gpuT) : cpuT;
    }

    static double Max(double a, double b) { return double.IsNaN(a) ? b : double.IsNaN(b) ? a : Math.Max(a, b); }

    double? Profile(string eff, FanChannel ch)
    {
        if (eff == "bios") return null;
        if (eff == "full") return 100;
        if (ch.Kind == "pump") return PumpFixed.ContainsKey(eff) ? PumpFixed[eff] : 85;
        if (ch.Kind == "gpu") return eff == "performance" ? Interp(GpuPerfCurve, gpuT) : (double?)null;   // driver curve otherwise
        var curves = ch.Kind == "cpu" || ch.Kind == "aio" ? CpuCurves : SysCurves;
        return Interp(curves.ContainsKey(eff) ? curves[eff] : curves["balanced"], ch.Kind == "sys" ? Max(cpuT, gpuT) : cpuT);
    }

    void Apply(FanChannel ch, double target)
    {
        double last;
        bool had = applied.TryGetValue(ch.Id, out last);
        if (!had) last = ch.Pct ?? target;
        // ramp: up fast (10 %/s), down slow (3 %/s); emergency jumps straight to 100
        double next = emergency ? target : target > last ? Math.Min(target, last + 10) : Math.Max(target, last - 3);
        if (had && Math.Abs(next - last) < 0.5) return;
        try
        {
            ch.Control.GetType().GetMethod("SetSoftware").Invoke(ch.Control, new object[] { (float)next });
            applied[ch.Id] = next;
            controls[ch.Id] = ch;
        }
        catch (Exception e) { Log.Write("fans: set " + ch.Name + " failed: " + (e.InnerException ?? e).Message); }
    }

    void Release(string id)
    {
        FanChannel ch;
        if (!controls.TryGetValue(id, out ch)) return;
        try
        {
            var t = ch.Control.GetType();
            if (ch.Safe.HasValue) t.GetMethod("SetSoftware").Invoke(ch.Control, new object[] { (float)ch.Safe.Value });
            else t.GetMethod("SetDefault").Invoke(ch.Control, null);
        }
        catch { }
        controls.Remove(id); applied.Remove(id);
    }

    public void ReleaseAll()
    {
        foreach (var id in controls.Keys.ToList()) Release(id);
    }

    static string Str(Dictionary<string, object> d, string k, string def) { object v; return d != null && d.TryGetValue(k, out v) && v is string ? (string)v : def; }
    static double Num(Dictionary<string, object> d, string k, double def) { double v = Js.Num(d, k) ?? def; return double.IsNaN(v) ? def : v; }
}

// Auto silent mode: idle (no mouse/keyboard for N minutes and the PC not busy) or a night window (unless gaming).
static class SilentMode
{
    [StructLayout(LayoutKind.Sequential)] struct LASTINPUTINFO { public uint cbSize, dwTime; }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO i);

    public static double IdleMinutes()
    {
        var li = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO)) };
        if (!GetLastInputInfo(ref li)) return 0;
        return unchecked((uint)Environment.TickCount - li.dwTime) / 60000.0;
    }

    // reason: "" (off), "idle" or "night"
    public static string Check(FanSettings s, double cpuLoad, double gpuLoad)
    {
        bool busy = cpuLoad >= 40 || gpuLoad >= 30;   // a game or a render: never go quiet
        if (s.IdleSilent && IdleMinutes() >= s.IdleMinutes && cpuLoad < 20 && gpuLoad < 15) return "idle";
        if (s.NightSilent && !busy && InWindow(DateTime.Now.TimeOfDay, s.NightFrom, s.NightTo)) return "night";
        return "";
    }

    static bool InWindow(TimeSpan now, string from, string to)
    {
        TimeSpan a, b;
        if (!TimeSpan.TryParse(from, out a) || !TimeSpan.TryParse(to, out b)) return false;
        return a <= b ? now >= a && now < b : now >= a || now < b;   // window may cross midnight
    }
}
