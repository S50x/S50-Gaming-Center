// S50 Gaming Center - what is remembered over time: game sessions, energy use, and the dust detector.
//   %ProgramData%\S50GamingCenter\sessions\*.json   one report per game session
//   %ProgramData%\S50GamingCenter\energy.json       watt-hours per day (CPU package + graphics card, not the whole PC)
//   %ProgramData%\S50GamingCenter\cooling.json      cooling measurements per day
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

// small helpers for the loosely typed dictionaries that travel between C#, JSON and the page
static class Js
{
    public static Dictionary<string, object> Obj(Dictionary<string, object> d, string k)
    {
        object v; return d != null && d.TryGetValue(k, out v) ? v as Dictionary<string, object> : null;
    }
    public static double? Num(Dictionary<string, object> d, string k)
    {
        object v;
        if (d == null || !d.TryGetValue(k, out v) || v == null || v is string || v is bool) return null;
        try { return Convert.ToDouble(v); } catch { return null; }
    }
    public static string Str(Dictionary<string, object> d, string k) { object v; return d != null && d.TryGetValue(k, out v) ? v as string : null; }
    public static bool Bool(Dictionary<string, object> d, string k, bool def) { object v; return d != null && d.TryGetValue(k, out v) && v is bool ? (bool)v : def; }
    public static List<Dictionary<string, object>> List(Dictionary<string, object> d, string k)
    {
        object v;
        if (d == null || !d.TryGetValue(k, out v) || v is string || !(v is IEnumerable)) return new List<Dictionary<string, object>>();
        return ((IEnumerable)v).OfType<Dictionary<string, object>>().ToList();
    }
    public static Dictionary<string, object> Load(string file)
    {
        try { return File.Exists(file) ? App.Json.Deserialize<Dictionary<string, object>>(File.ReadAllText(file)) : null; }
        catch (Exception e) { Log.Write("read " + Path.GetFileName(file) + ": " + e.Message); return null; }
    }
    // write beside, then swap: a power cut never leaves half a file
    public static void Save(string file, object o)
    {
        try
        {
            string tmp = file + ".tmp";
            File.WriteAllText(tmp, App.Json.Serialize(o));
            if (File.Exists(file)) File.Replace(tmp, file, null); else File.Move(tmp, file);
        }
        catch (Exception e) { Log.Write("save " + Path.GetFileName(file) + ": " + e.Message); }
    }
}

// ==================================================================== frame times of a whole session
class FrameHist
{
    const double Step = 0.02;
    class Chain { public int[] N = new int[25000]; public long Count; public double Sum; }   // 0.02 ms steps up to 500 ms
    readonly Dictionary<string, Chain> chains = new Dictionary<string, Chain>();      // also the lock: PresentMon's reader thread adds

    public void Clear() { lock (chains) chains.Clear(); }

    public void Add(string chain, double ms)
    {
        if (ms <= 0 || ms > 1000) return;       // more than a second is a loading screen, not a frame
        lock (chains)
        {
            Chain c;
            if (!chains.TryGetValue(chain, out c)) { if (chains.Count >= 8) return; chains[chain] = c = new Chain(); }
            c.N[Math.Min(c.N.Length - 1, (int)(ms / Step))]++;
            c.Count++; c.Sum += ms;
        }
    }

    // Average FPS, and the frame rate that 99 % of the frames beat. A percentile, because one loading hitch
    // would otherwise decide the number for the whole evening.
    public bool Result(out double fps, out double low, out long frames) { lock (chains) return Compute(out fps, out low, out frames); }

    bool Compute(out double fps, out double low, out long frames)
    {
        fps = low = 0; frames = 0;
        var c = chains.Values.OrderByDescending(x => x.Count).FirstOrDefault();
        if (c == null || c.Count < 300) return false;
        frames = c.Count; fps = 1000.0 * c.Count / c.Sum;
        long need = (long)Math.Ceiling(c.Count / 100.0), seen = 0;
        for (int i = c.N.Length - 1; i >= 0; i--)
        {
            seen += c.N[i];
            if (seen >= need) { low = 1000 / ((i + 0.5) * Step); break; }
        }
        low = Math.Min(low, fps);
        return true;
    }
}

// ==================================================================== game sessions
class SessionRecorder
{
    public const int MinSeconds = 120, MaxPoints = 240;
    class Stat
    {
        double sum; int n; public double Max = double.MinValue;
        public void Add(double? v) { if (!v.HasValue) return; sum += v.Value; n++; Max = Math.Max(Max, v.Value); }
        public object Out() { return n == 0 ? null : new Dictionary<string, object> { { "avg", Math.Round(sum / n) }, { "max", Math.Round(Max) } }; }
    }

    readonly string dir;
    string id, name, path;
    DateTime start, lastSave, lastTick;
    double secs, active, wh, stepAcc;
    int step, hz;
    Stat cpuT, gpuT, cpuL, gpuL, cpuW, gpuW, ram, vram;
    Dictionary<string, int> limits;
    List<double?[]> pts, bucket;

    public SessionRecorder(string dataDir) { dir = Path.Combine(dataDir, "sessions"); Directory.CreateDirectory(dir); }
    public bool Active { get { return id != null; } }

    public void Begin(string gameName, string exe, int refresh, DateTime now)
    {
        id = now.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
        name = gameName; path = exe; hz = refresh; start = lastSave = lastTick = now;
        secs = active = wh = stepAcc = 0; step = 5;
        cpuT = new Stat(); gpuT = new Stat(); cpuL = new Stat(); gpuL = new Stat(); cpuW = new Stat(); gpuW = new Stat(); ram = new Stat(); vram = new Stat();
        limits = new Dictionary<string, int> { { "gpu", 0 }, { "cpu", 0 }, { "cap", 0 } };
        pts = new List<double?[]>(); bucket = new List<double?[]>();
    }

    public void Tick(Dictionary<string, object> hw, double? fps, string limit, bool focused, FrameHist hist, DateTime now)
    {
        if (id == null) return;
        double dt = Math.Max(0, Math.Min(5, (now - lastTick).TotalSeconds)); lastTick = now;   // a sleeping PC is not play time
        secs += dt;
        var c = Js.Obj(hw, "cpu"); var g = Js.Obj(hw, "gpu"); var r = Js.Obj(hw, "ram");
        wh += ((Js.Num(c, "power") ?? 0) + (Js.Num(g, "power") ?? 0)) * dt / 3600;
        double? ct = Js.Num(c, "temp"), gt = Js.Num(g, "temp");
        cpuT.Add(ct); gpuT.Add(gt); cpuL.Add(Js.Num(c, "load")); gpuL.Add(Js.Num(g, "load"));
        cpuW.Add(Js.Num(c, "power")); gpuW.Add(Js.Num(g, "power")); ram.Add(Js.Num(r, "used")); vram.Add(Js.Num(g, "vramUsed"));
        if (focused)
        {
            active += dt;
            if (!string.IsNullOrEmpty(limit) && limits.ContainsKey(limit)) limits[limit]++;
        }
        bucket.Add(new[] { focused ? fps : null, ct, gt });
        stepAcc += dt;
        if (stepAcc >= step)
        {
            stepAcc = 0; pts.Add(Mean(bucket)); bucket.Clear();
            if (pts.Count > MaxPoints)
            {
                var half = new List<double?[]>();
                for (int i = 0; i < pts.Count; i += 2) half.Add(Mean(pts.Skip(i).Take(2).ToList()));
                pts = half; step *= 2;
            }
        }
        if (secs >= MinSeconds && (now - lastSave).TotalSeconds >= 60) { lastSave = now; Js.Save(FileOf(id), Report(hist, now)); }
    }

    // returns the report, or null when it was too short to keep (launchers, quick checks)
    public Dictionary<string, object> End(FrameHist hist, DateTime now)
    {
        if (id == null) return null;
        Dictionary<string, object> rep = null;
        if (secs >= MinSeconds) { rep = Report(hist, now); Js.Save(FileOf(id), rep); }
        id = null;
        return rep;
    }

    static double?[] Mean(List<double?[]> rows)
    {
        var o = new double?[3];
        for (int k = 0; k < 3; k++)
        {
            var v = rows.Where(r => r[k].HasValue).Select(r => r[k].Value).ToList();
            o[k] = v.Count == 0 ? (double?)null : Math.Round(v.Average());
        }
        return o;
    }

    Dictionary<string, object> Report(FrameHist hist, DateTime now)
    {
        double fps, low; long frames;
        bool has = hist.Result(out fps, out low, out frames);
        return new Dictionary<string, object> {
            { "id", id }, { "name", name }, { "path", path }, { "start", start.ToString("s") }, { "end", now.ToString("s") },
            { "secs", (int)secs }, { "active", (int)active }, { "hz", hz },
            { "fps", has ? (object)Math.Round(fps) : null }, { "low", has ? (object)Math.Round(low) : null }, { "frames", frames },
            { "cpuT", cpuT.Out() }, { "gpuT", gpuT.Out() }, { "cpuL", cpuL.Out() }, { "gpuL", gpuL.Out() },
            { "cpuW", cpuW.Out() }, { "gpuW", gpuW.Out() }, { "ram", ram.Out() }, { "vram", vram.Out() },
            { "wh", Math.Round(wh, 1) }, { "limits", limits.ToDictionary(kv => kv.Key, kv => (object)kv.Value) },
            { "step", step }, { "pts", pts.Select(p => (object)p).ToList() } };
    }

    // ---------------------------------------------------------------- reading them back
    static bool Valid(string sid) { return sid != null && Regex.IsMatch(sid, @"^\d{8}-\d{6}$"); }   // ids come from the page: never a path
    string FileOf(string sid) { return Path.Combine(dir, sid + ".json"); }

    public List<object> List()
    {
        var list = new List<object>();
        foreach (var f in Directory.GetFiles(dir, "*.json").OrderByDescending(x => x, StringComparer.Ordinal).Take(300))
        {
            var d = Js.Load(f);
            if (d == null || Js.Str(d, "id") == null || Js.Str(d, "id") == id) continue;
            d.Remove("pts");
            list.Add(d);
        }
        return list;
    }
    public Dictionary<string, object> Get(string sid) { return Valid(sid) ? Js.Load(FileOf(sid)) : null; }
    public void Delete(string sid) { if (Valid(sid) && sid != id) try { File.Delete(FileOf(sid)); } catch (Exception e) { Log.Write("delete session: " + e.Message); } }
}

// ==================================================================== energy per day
class EnergyMeter
{
    readonly string file;
    readonly object gate = new object();
    readonly SortedDictionary<string, double[]> days = new SortedDictionary<string, double[]>(StringComparer.Ordinal);   // date -> Wh, seconds, Wh while gaming
    readonly Queue<double[]> live = new Queue<double[]>();       // last five minutes: CPU W, GPU W
    DateTime last = DateTime.MinValue, saved = DateTime.UtcNow;

    public EnergyMeter(string dataDir)
    {
        file = Path.Combine(dataDir, "energy.json");
        var d = Js.Load(file);
        if (d == null) return;
        foreach (var kv in d)
        {
            var a = kv.Value as IEnumerable;
            if (a == null || kv.Value is string) continue;
            var v = a.Cast<object>().Select(Convert.ToDouble).ToArray();
            if (v.Length == 3) days[kv.Key] = v;
        }
    }

    public void Tick(Dictionary<string, object> hw, bool playing, DateTime now)
    {
        double? c = Js.Num(Js.Obj(hw, "cpu"), "power"), g = Js.Num(Js.Obj(hw, "gpu"), "power");
        double dt = last == DateTime.MinValue ? 0 : (now - last).TotalSeconds;
        last = now;
        if (!c.HasValue && !g.HasValue) return;
        double w = (c ?? 0) + (g ?? 0);
        lock (gate)
        {
            live.Enqueue(new[] { c ?? 0, g ?? 0 });
            while (live.Count > 300) live.Dequeue();
            if (dt > 0 && dt <= 5)
            {
                string k = now.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
                double[] v;
                if (!days.TryGetValue(k, out v)) days[k] = v = new double[3];
                v[0] += w * dt / 3600; v[1] += dt; if (playing) v[2] += w * dt / 3600;
            }
        }
        if ((DateTime.UtcNow - saved).TotalSeconds >= 60) Save();
    }

    public void Save()
    {
        saved = DateTime.UtcNow;
        lock (gate) Js.Save(file, days.ToDictionary(kv => kv.Key, kv => (object)kv.Value.Select(x => Math.Round(x, 2)).ToArray()));
    }

    public Dictionary<string, object> Out()
    {
        lock (gate)
            return new Dictionary<string, object> {
                { "days", days.Skip(Math.Max(0, days.Count - 60)).Select(kv => (object)new Dictionary<string, object> { { "d", kv.Key }, { "wh", Math.Round(kv.Value[0], 1) }, { "secs", (int)kv.Value[1] }, { "game", Math.Round(kv.Value[2], 1) } }).ToList() },
                { "live", live.Select(x => (object)x).ToList() } };
    }
}

// ==================================================================== dust detector
// Dust shows up as a cooler that needs a bigger temperature difference to move the same watts at the same fan speed.
// So this never compares plain temperatures. While the load is steady for three minutes it measures
//     r = (chip temperature - board temperature) / watts * sqrt(fan)
// The board temperature stands in for the room, so a hot summer is not mistaken for dust. sqrt(fan) removes most of
// the effect of a different fan speed. The first 5 days are the reference, the latest 3 days are compared with it,
// and the difference is turned back into degrees at the usual load.
class DustDetector
{
    public const int BaseDays = 5, RecentDays = 3, Window = 180;
    public const double Watch = 5, Dusty = 8;      // degrees

    class Day { public string D; public int N; public double R, P, F, T, S; }
    class Unit { public List<Day> Days = new List<Day>(); public List<double[]> Win = new List<double[]>(); public double MinPower, MinFan; }

    readonly string file;
    readonly object gate = new object();
    readonly Dictionary<string, Unit> units;
    string cleaned = "";

    public DustDetector(string dataDir)
    {
        file = Path.Combine(dataDir, "cooling.json");
        units = new Dictionary<string, Unit> { { "gpu", new Unit { MinPower = 120, MinFan = 20 } }, { "cpu", new Unit { MinPower = 50, MinFan = 200 } } };
        var d = Js.Load(file);
        if (d == null) return;
        cleaned = Js.Str(d, "cleaned") ?? "";
        foreach (var u in units)
            foreach (var x in Js.List(d, u.Key))
                u.Value.Days.Add(new Day { D = Js.Str(x, "d"), N = (int)(Js.Num(x, "n") ?? 1), R = Js.Num(x, "r") ?? 0, P = Js.Num(x, "p") ?? 0, F = Js.Num(x, "f") ?? 0, T = Js.Num(x, "t") ?? 0, S = Js.Num(x, "s") ?? 0 });
    }

    public void Tick(Dictionary<string, object> hw, DateTime now)
    {
        var temps = Js.Obj(hw, "fanCtl");
        object tv; double sys = 0;
        var map = temps != null && temps.TryGetValue("temps", out tv) ? tv as Dictionary<string, double> : null;
        bool room = map != null && map.TryGetValue("system", out sys) && sys > 5;
        foreach (var kv in units)
        {
            var h = Js.Obj(hw, kv.Key);
            Sample(kv.Value, room ? Js.Num(h, "temp") : null, sys, Js.Num(h, "power"), Js.Num(h, "fan"), now);
        }
    }

    void Sample(Unit u, double? t, double sys, double? p, double? f, DateTime now)
    {
        if (!t.HasValue || !p.HasValue || !f.HasValue || p < u.MinPower || f < u.MinFan) { u.Win.Clear(); return; }
        u.Win.Add(new[] { t.Value, sys, p.Value, f.Value });
        if (u.Win.Count < Window) return;
        double T = Avg(u.Win, 0), S = Avg(u.Win, 1), P = Avg(u.Win, 2), F = Avg(u.Win, 3);
        double drift = Avg(u.Win.Skip(Window * 2 / 3), 0) - Avg(u.Win.Take(Window / 3), 0);
        if (Math.Abs(drift) > 2 || Spread(u.Win, 2, P) > 0.15 || Spread(u.Win, 3, F) > 0.15 || T - S < 3) { u.Win.RemoveRange(0, 30); return; }   // not settled yet
        u.Win.Clear();
        lock (gate)
        {
            string k = now.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
            var day = u.Days.LastOrDefault();
            if (day == null || day.D != k) u.Days.Add(day = new Day { D = k });
            day.N++;
            double w = 1.0 / day.N;
            day.R += ((T - S) / P * Math.Sqrt(F) - day.R) * w; day.P += (P - day.P) * w; day.F += (F - day.F) * w; day.T += (T - day.T) * w; day.S += (S - day.S) * w;
            Save();
        }
    }

    static double Avg(IEnumerable<double[]> w, int i) { return w.Average(x => x[i]); }
    static double Spread(List<double[]> w, int i, double mean) { return mean <= 0 ? 1 : Math.Sqrt(w.Average(x => (x[i] - mean) * (x[i] - mean))) / mean; }
    static double Median(IEnumerable<double> v) { var a = v.OrderBy(x => x).ToArray(); return a.Length % 2 == 1 ? a[a.Length / 2] : (a[a.Length / 2 - 1] + a[a.Length / 2]) / 2; }

    void Save()
    {
        var o = new Dictionary<string, object> { { "cleaned", cleaned } };
        foreach (var u in units)
            o[u.Key] = u.Value.Days.Select(d => (object)new Dictionary<string, object> {
                { "d", d.D }, { "n", d.N }, { "r", Math.Round(d.R, 4) }, { "p", Math.Round(d.P, 1) }, { "f", Math.Round(d.F, 1) }, { "t", Math.Round(d.T, 1) }, { "s", Math.Round(d.S, 1) } }).ToList();
        Js.Save(file, o);
    }

    // The user cleaned the PC: start a new reference. Older days stay in the file but no longer count.
    public void Cleaned(DateTime now)
    {
        lock (gate)
        {
            cleaned = now.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
            foreach (var u in units.Values) { u.Days.RemoveAll(d => d.D == cleaned); u.Win.Clear(); }   // today mixes before and after
            Save();
        }
    }

    // state: learning | ok | watch | dusty
    public Dictionary<string, object> Status()
    {
        var o = new Dictionary<string, object> { { "cleaned", cleaned }, { "need", BaseDays + RecentDays } };
        lock (gate)
            foreach (var kv in units)
            {
                var days = kv.Value.Days.Where(d => string.CompareOrdinal(d.D, cleaned) >= 0).ToList();
                var r = new Dictionary<string, object> { { "days", days.Count } };
                if (days.Count > 0) { var l = days[days.Count - 1]; r["temp"] = Math.Round(l.T); r["watts"] = Math.Round(l.P); r["last"] = l.D; }
                if (days.Count < BaseDays + RecentDays) r["state"] = "learning";
                else
                {
                    var b = days.Take(BaseDays).ToList();
                    double diff = Median(days.Skip(days.Count - RecentDays).Select(d => d.R)) - Median(b.Select(d => d.R));
                    double deg = diff * b.Average(d => d.P) / Math.Sqrt(b.Average(d => d.F));
                    r["deg"] = Math.Round(deg, 1);
                    r["state"] = deg >= Dusty ? "dusty" : deg >= Watch ? "watch" : "ok";
                }
                o[kv.Key] = r;
            }
        return o;
    }
}
