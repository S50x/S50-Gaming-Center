// S50 Gaming Center - game detection, FPS (Intel PresentMon), bottleneck detector and gaming mode.
//
// Nothing here touches the game itself: detection looks at the foreground window's exe path, and FPS comes from
// Windows' own event tracing through PresentMon (no injection, no hooks), so there is nothing in the game process.
//
// Gaming mode changes three things, all optional, and undoes them when the game closes:
//   power plan (only from Balanced / Power saver to High performance), a fan profile, and closing chosen apps.
// What has to be undone is also written to restore.json, so a crash or power cut is repaired on the next start.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

class GameSettings
{
    public bool Enabled = true, Overlay = true, Power = true;
    public string Fans = "keep";                       // keep | silent | balanced | performance | full
    public string When = "always";                     // the overlay in games: always | cpu | gpu | hw (either) | cap = only while that limits the FPS
    public List<string> Close = new List<string>();     // exe paths to close while playing
    public HashSet<string> Added = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> Ignored = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    public static volatile GameSettings Current = new GameSettings();

    public static GameSettings From(Dictionary<string, object> d)
    {
        var s = new GameSettings();
        if (d == null) return s;
        object v;
        if (d.TryGetValue("enabled", out v) && v is bool) s.Enabled = (bool)v;
        if (d.TryGetValue("overlay", out v) && v is bool) s.Overlay = (bool)v;
        if (d.TryGetValue("power", out v) && v is bool) s.Power = (bool)v;
        if (d.TryGetValue("fans", out v) && v is string) s.Fans = (string)v;
        if (d.TryGetValue("when", out v) && Array.IndexOf(new[] { "cpu", "gpu", "hw", "cap" }, v as string) >= 0) s.When = (string)v;
        s.Close.AddRange(Strings(d, "close"));
        foreach (var p in Strings(d, "added")) s.Added.Add(p);
        foreach (var p in Strings(d, "ignored")) s.Ignored.Add(p);
        return s;
    }

    static IEnumerable<string> Strings(Dictionary<string, object> d, string k)
    {
        object v;
        if (!d.TryGetValue(k, out v) || v is string || !(v is IEnumerable)) return new string[0];
        return ((IEnumerable)v).OfType<string>().ToList();
    }
}

// ==================================================================== which exe is a game
static class GameFinder
{
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageNameW(IntPtr h, uint flags, StringBuilder name, ref int size);

    static HashSet<string> known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    static DateTime knownAt = DateTime.MinValue;

    static readonly string[] Folders = {
        @"\steamapps\common\", @"\epic games\", @"\xboxgames\", @"\ea games\", @"\eaplay\", @"\riot games\",
        @"\ubisoft\", @"\ubisoft game launcher\games\", @"\gog galaxy\games\", @"\gog games\", @"\roblox\versions\" };
    static readonly string[] NotFolders = { @"\epic games\launcher\", @"\riot games\riot client\", @"\steamworks shared\", @"\wallpaper_engine\", @"\epic online services\" };
    static readonly string[] NotNames = {
        "launcher", "crash", "setup", "install", "unins", "redist", "helper", "easyanticheat", "beservice", "battleye",
        "webview", "cefprocess", "upc.exe", "uplay", "ubisoftconnect", "studio", "steamvr", "vrserver" };

    public static int ForegroundPid()
    {
        int pid; GetWindowThreadProcessId(GetForegroundWindow(), out pid);
        return pid;
    }

    // Limited query right only: works for other users' and protected processes, and asks nothing of the game.
    public static string PathOf(int pid)
    {
        if (pid <= 4) return "";
        IntPtr h = OpenProcess(0x1000, false, pid);
        if (h == IntPtr.Zero) return "";
        try
        {
            var sb = new StringBuilder(1024); int n = sb.Capacity;
            return QueryFullProcessImageNameW(h, 0, sb, ref n) ? sb.ToString() : "";
        }
        finally { CloseHandle(h); }
    }

    // Windows keeps its own list of games it has recognised on this PC (used by Game Bar).
    static void RefreshKnown()
    {
        if ((DateTime.UtcNow - knownAt).TotalSeconds < 60) return;
        knownAt = DateTime.UtcNow;
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"System\GameConfigStore\Children"))
                if (k != null)
                    foreach (var name in k.GetSubKeyNames())
                        using (var c = k.OpenSubKey(name))
                        {
                            var p = c == null ? null : c.GetValue("MatchedExeFullPath") as string;
                            if (!string.IsNullOrEmpty(p)) set.Add(p);
                        }
        }
        catch { }
        known = set;
    }

    public static bool IsGame(string path, GameSettings s)
    {
        if (string.IsNullOrEmpty(path) || s.Ignored.Contains(path)) return false;
        if (s.Added.Contains(path)) return true;
        string p = path.ToLowerInvariant(), file = Path.GetFileName(p);
        if (NotNames.Any(n => file.Contains(n)) || NotFolders.Any(n => p.Contains(n))) return false;
        if (Folders.Any(f => p.Contains(f))) return true;
        RefreshKnown();
        return known.Contains(path);
    }

    // games on this PC that Windows has recognised or the user has added
    public static List<string> Installed(GameSettings s)
    {
        RefreshKnown();
        return s.Added.Concat(known).Distinct(StringComparer.OrdinalIgnoreCase).Where(p => IsGame(p, s) && File.Exists(p)).ToList();
    }

    public static string NiceName(string path)
    {
        string p = path.ToLowerInvariant();
        foreach (var f in Folders)
        {
            if (f.Contains("roblox")) continue;
            int i = p.IndexOf(f);
            if (i < 0) continue;
            string rest = path.Substring(i + f.Length);
            int slash = rest.IndexOf('\\');
            if (slash > 0) return rest.Substring(0, slash);
        }
        try
        {
            var v = FileVersionInfo.GetVersionInfo(path);
            if (!string.IsNullOrWhiteSpace(v.ProductName)) return v.ProductName.Trim();
            if (!string.IsNullOrWhiteSpace(v.FileDescription)) return v.FileDescription.Trim();
        }
        catch { }
        return Path.GetFileNameWithoutExtension(path);
    }
}

// ==================================================================== FPS through PresentMon
struct Frame { public double T, Ms, GpuBusy; public string Chain; }

class FpsStats { public double Fps, Low1, FrameMs, GpuShare, Steady, MedianMs, Fps5; public int Frames; }

class FpsReader
{
    const string Session = "S50GamingCenter";
    readonly string exe;
    readonly object gate = new object();
    readonly Queue<Frame> frames = new Queue<Frame>();
    Process proc;
    DateTime lastRow = DateTime.MinValue;
    public string Error = "";
    public readonly FrameHist Hist = new FrameHist();   // the whole session, only while the game is in front
    public volatile bool Focused;

    public FpsReader(string exePath) { exe = exePath; }
    public bool Installed { get { return File.Exists(exe); } }
    public bool Running { get { var p = proc; try { return p != null && !p.HasExited; } catch { return false; } } }

    public void Start(int pid)
    {
        Stop();
        lock (gate) frames.Clear();
        Hist.Clear();
        lastRow = DateTime.MinValue;
        if (!Installed) { Error = "missing"; return; }
        try
        {
            var psi = new ProcessStartInfo(exe,
                "--process_id " + pid + " --output_stdout --no_console_stats --no_track_input --terminate_on_proc_exit --stop_existing_session --session_name " + Session)
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            var p = Process.Start(psi);
            proc = p; Error = "";
            new Thread(() => ReadLoop(p)) { IsBackground = true, Name = "presentmon" }.Start();
            new Thread(() =>
            {
                try { string e = p.StandardError.ReadToEnd().Trim(); if (e.StartsWith("error")) { Error = e; Log.Write("presentmon: " + e); } } catch { }
            }) { IsBackground = true }.Start();
        }
        catch (Exception e) { Error = e.Message; Log.Write("presentmon: " + e.Message); }
    }

    // Ending the trace session makes PresentMon exit by itself; killing it would leave the session behind in Windows.
    public void Stop()
    {
        var p = proc; proc = null;
        if (p == null) return;
        try
        {
            if (!p.HasExited)
            {
                using (var q = Process.Start(new ProcessStartInfo(exe, "--terminate_existing_session --session_name " + Session) { UseShellExecute = false, CreateNoWindow = true }))
                    q.WaitForExit(3000);
                if (!p.WaitForExit(2000)) p.Kill();
            }
        }
        catch { }
    }

    void ReadLoop(Process p)
    {
        try
        {
            string line = p.StandardOutput.ReadLine();
            while (line != null && !line.StartsWith("Application,")) line = p.StandardOutput.ReadLine();
            if (line == null) return;
            var head = line.Split(',');
            int iT = Array.IndexOf(head, "TimeInMs"), iMs = Array.IndexOf(head, "MsBetweenPresents"),
                iBusy = Array.IndexOf(head, "MsGPUBusy"), iChain = Array.IndexOf(head, "SwapChainAddress");
            if (iT < 0 || iMs < 0) { Error = "unexpected columns"; Log.Write("presentmon: unexpected columns: " + line); return; }
            while ((line = p.StandardOutput.ReadLine()) != null)
            {
                var c = line.Split(',');
                if (c.Length < head.Length || p != proc) continue;
                var f = new Frame { T = Num(c[iT]), Ms = Num(c[iMs]), GpuBusy = iBusy < 0 ? 0 : Num(c[iBusy]), Chain = iChain < 0 ? "" : c[iChain] };
                if (f.Ms <= 0 || f.Ms > 5000) continue;
                if (Focused) Hist.Add(f.Chain, f.Ms);
                lock (gate)
                {
                    frames.Enqueue(f);
                    lastRow = DateTime.UtcNow;
                    while (frames.Count > 0 && f.T - frames.Peek().T > 60000) frames.Dequeue();   // keep one minute
                }
            }
        }
        catch { }
    }

    static double Num(string s)
    {
        double v; return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : 0;   // "NA" -> 0
    }

    public FpsStats Stats()
    {
        Frame[] all;
        lock (gate)
        {
            if (frames.Count == 0 || (DateTime.UtcNow - lastRow).TotalSeconds > 3) return null;
            all = frames.ToArray();
        }
        return Compute(all);
    }

    // fps / frame time: last second. GPU share and steadiness (share of frames within 15 % of the median, so a single
    // hitch does not hide a V-Sync lock): last 5 s. 1 % low: average of the slowest 1 % of the last minute.
    public static FpsStats Compute(Frame[] all)
    {
        double now = all.Max(f => f.T);
        var chain = all.Where(f => now - f.T <= 5000).GroupBy(f => f.Chain).OrderByDescending(g => g.Count()).First().Key;
        var mine = all.Where(f => f.Chain == chain).ToArray();
        double last = mine.Max(f => f.T);
        var sec = mine.Where(f => last - f.T <= 1000).ToArray();
        var five = mine.Where(f => last - f.T <= 5000).ToArray();
        double avg = sec.Average(f => f.Ms);
        var sorted = five.Select(f => f.Ms).OrderBy(x => x).ToArray();
        double med = sorted[sorted.Length / 2];
        int slow = Math.Max(1, (int)Math.Ceiling(mine.Length / 100.0));
        double worst = mine.Select(f => f.Ms).OrderByDescending(x => x).Take(slow).Average();
        return new FpsStats {
            Fps = 1000 / avg, FrameMs = avg, Low1 = 1000 / worst, Frames = mine.Length,
            GpuShare = Math.Min(1, five.Sum(f => f.GpuBusy) / five.Sum(f => f.Ms)),
            MedianMs = med, Fps5 = 1000.0 * five.Length / five.Sum(f => f.Ms), Steady = five.Count(f => Math.Abs(f.Ms - med) <= 0.15 * med) / (double)five.Length };
    }
}

// ==================================================================== what limits the frame rate
static class Bottleneck
{
    // "gpu"  the card is busy for (almost) the whole frame
    // "cap"  steady frame times sitting on a known limit (V-Sync, monitor refresh, an fps limiter)
    // "cpu"  the card is waiting: the CPU or the game engine can't feed it faster
    public static string Classify(FpsStats s, double gpuLoad, int refreshHz)
    {
        if (s == null || s.Frames < 60) return "";
        if (s.GpuShare >= 0.90 || gpuLoad >= 95) return "gpu";
        if (s.Steady >= 0.80 && NearCap(1000 / s.MedianMs, refreshHz)) return "cap";
        // uneven frames, but the average over 5 s sits exactly on the monitor limit: still the limit, not the CPU
        if (s.Steady >= 0.40 && refreshHz > 0 && new[] { refreshHz, refreshHz - 3, refreshHz - refreshHz * refreshHz / 3600.0 }.Any(c => Math.Abs(s.Fps5 - c) <= c * 0.007)) return "cap";
        return "cpu";
    }

    static bool NearCap(double fps, int hz)
    {
        var caps = new List<double> { 30, 40, 60, 90, 120, 144, 165, 180, 240 };
        if (hz > 0) caps.AddRange(new double[] { hz, hz - 3, hz / 2.0, hz - hz * hz / 3600.0 });   // last one: NVIDIA Reflex + V-Sync
        return caps.Any(c => Math.Abs(fps - c) <= Math.Max(0.7, c * 0.012));
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string name;
        public short spec, driver, size, extra; public int fields, x, y, orient, fixedOut;
        public short color, duplex, yres, tt, collate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string form;
        public short logPix; public int bpp, w, h, flags, hz, a, b, c, d, e, f, g, i;
    }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettingsW(string dev, int mode, ref DEVMODE dm);

    public static int RefreshHz()
    {
        var dm = new DEVMODE(); dm.size = (short)Marshal.SizeOf(typeof(DEVMODE));
        return EnumDisplaySettingsW(null, -1, ref dm) ? dm.hz : 0;
    }
}

// ==================================================================== the game loop
class Gaming
{
    [DllImport("powrprof.dll")] static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr guid);
    [DllImport("powrprof.dll")] static extern uint PowerSetActiveScheme(IntPtr root, ref Guid guid);
    [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);

    static readonly Guid Balanced = new Guid("381b4222-f694-41f0-9685-ff5bb260df2e");
    static readonly Guid Saver = new Guid("a1841308-3541-4fab-bc81-f71556f20b4a");
    static readonly Guid High = new Guid("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");

    public static Gaming Current;
    // read by the fan engine / silent mode on the sensor thread
    public static volatile string FanOverride;
    public static volatile bool Playing;

    readonly Func<Dictionary<string, object>> state;
    readonly FpsReader fps;
    readonly Thread thread;
    readonly string restoreFile;
    public readonly SessionRecorder Sessions;
    public static Action<Dictionary<string, object>> SessionEnded;      // the finished report, on the gaming thread
    volatile bool running = true;
    volatile Dictionary<string, object> status = new Dictionary<string, object>();

    int pid, candPid, candTicks, limitTicks, hz;
    string path = "", name = "", limit = "", limitCand = "";
    DateTime since;
    bool applied;
    Guid? prevPlan;
    readonly List<string> closed = new List<string>();
    readonly List<string> recent = new List<string>();   // last foreground apps that aren't games ("add as a game")

    public Gaming(string presentMon, string dataDir, Func<Dictionary<string, object>> stateSource)
    {
        Current = this;
        state = stateSource;
        fps = new FpsReader(presentMon);
        restoreFile = Path.Combine(dataDir, "restore.json");
        Sessions = new SessionRecorder(dataDir);
        thread = new Thread(Loop) { IsBackground = true, Name = "gaming" };
        thread.Start();
    }

    public Dictionary<string, object> Status() { return status; }

    public void Stop()
    {
        if (!running) return;
        running = false;
        try { thread.Join(8000); } catch { }
        fps.Stop();
        EndSession();
        Restore();
    }

    void EndSession()
    {
        try
        {
            var rep = Sessions.End(fps.Hist, DateTime.Now);
            if (rep != null && running && SessionEnded != null) SessionEnded(rep);
        }
        catch (Exception e) { Log.Write("session report: " + e.Message); }
    }

    void Loop()
    {
        RepairAfterCrash();
        while (running)
        {
            try { Tick(); } catch (Exception e) { Log.Write("gaming: " + e.Message); }
            Thread.Sleep(1000);
        }
    }

    void Tick()
    {
        var s = GameSettings.Current;
        int fg = GameFinder.ForegroundPid();
        string fgPath = GameFinder.PathOf(fg);

        if (pid != 0 && (!Alive(pid, path) || s.Ignored.Contains(path))) End();

        if (GameFinder.IsGame(fgPath, s))
        {
            candTicks = fg == candPid ? candTicks + 1 : 1;
            candPid = fg;
            if (fg != pid && candTicks >= 2) { if (pid != 0) End(); Begin(fg, fgPath); }
        }
        else { candPid = 0; candTicks = 0; Remember(fgPath); }

        if (pid != 0)
        {
            if (s.Enabled && !applied) Apply(s);
            else if (!s.Enabled && applied) Restore();
        }
        FanOverride = pid != 0 && s.Enabled && s.Fans != "keep" ? s.Fans : null;
        Publish(fg);
    }

    void Begin(int p, string exe)
    {
        pid = p; path = exe; name = GameFinder.NiceName(exe); since = DateTime.UtcNow; limit = limitCand = ""; limitTicks = 0;
        hz = Bottleneck.RefreshHz();
        Playing = true;
        Log.Write("game started: " + name + " (" + Path.GetFileName(exe) + ", pid " + p + ")");
        fps.Focused = true;
        Sessions.Begin(name, exe, hz, DateTime.Now);
        fps.Start(p);
    }

    void End()
    {
        Log.Write("game ended: " + name + " after " + (int)(DateTime.UtcNow - since).TotalMinutes + " min");
        pid = 0; path = name = ""; Playing = false; FanOverride = null;
        fps.Stop();
        EndSession();
        Restore();
    }

    static bool Alive(int p, string exe) { return string.Equals(GameFinder.PathOf(p), exe, StringComparison.OrdinalIgnoreCase); }

    void Remember(string p)
    {
        if (string.IsNullOrEmpty(p)) return;
        if (p.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows), StringComparison.OrdinalIgnoreCase)) return;
        if (App.IsSelf(p)) return;
        if (recent.Count > 0 && recent[0] == p) return;
        recent.Remove(p); recent.Insert(0, p);
        if (recent.Count > 6) recent.RemoveAt(6);
    }

    void Publish(int fg)
    {
        var d = new Dictionary<string, object> {
            { "playing", pid != 0 }, { "presentmon", fps.Installed }, { "error", fps.Error }, { "applied", applied },
            { "hz", hz }, { "recent", recent.Select(p => (object)new Dictionary<string, object> { { "path", p }, { "name", GameFinder.NiceName(p) } }).ToList() } };
        if (pid != 0)
        {
            d["name"] = name; d["path"] = path; d["focused"] = fg == pid;
            d["minutes"] = (int)(DateTime.UtcNow - since).TotalMinutes;
            d["planChanged"] = prevPlan.HasValue; d["closed"] = closed.Select(Path.GetFileNameWithoutExtension).ToList();
            fps.Focused = fg == pid;
            var st = fps.Stats();
            if (st != null)
            {
                d["fps"] = Math.Round(st.Fps); d["low"] = Math.Round(st.Low1); d["ms"] = Math.Round(st.FrameMs, 1);
                d["gpuShare"] = Math.Round(st.GpuShare * 100);
                // in the background many games throttle themselves, so only judge while it is in front
                string now = fg == pid ? Bottleneck.Classify(st, GpuLoad(), hz) : "";
                limitTicks = now == limitCand ? limitTicks + 1 : 1; limitCand = now;
                if (limitTicks >= 3) limit = now;      // hold the verdict until it is stable for 3 s
                d["limit"] = limit;
            }
            Sessions.Tick(state(), st == null ? (double?)null : st.Fps, limit, fg == pid, fps.Hist, DateTime.Now);
        }
        status = d;
    }

    double GpuLoad()
    {
        object g, v;
        var s = state();
        if (s.TryGetValue("gpu", out g) && g is Dictionary<string, object> && ((Dictionary<string, object>)g).TryGetValue("load", out v)) return Convert.ToDouble(v);
        return 0;
    }

    // ---------------------------------------------------------------- gaming mode on / off
    void Apply(GameSettings s)
    {
        applied = true;
        if (s.Power)
        {
            Guid? cur = ActivePlan();
            if (cur == Balanced || cur == Saver)       // High / Ultimate / custom plans are left alone
            {
                Guid high = High;
                if (PowerSetActiveScheme(IntPtr.Zero, ref high) == 0 && ActivePlan() == High) { prevPlan = cur; SaveRestore(); Log.Write("gaming mode: High performance plan"); }
            }
        }
        foreach (var exe in s.Close)
        {
            if (!running) break;
            if (string.Equals(exe, path, StringComparison.OrdinalIgnoreCase) || !MayClose(exe) || !CloseApp(exe)) continue;
            closed.Add(exe); SaveRestore();
            Log.Write("gaming mode: closed " + Path.GetFileName(exe));
        }
    }

    void Restore()
    {
        if (!applied && prevPlan == null && closed.Count == 0) return;
        applied = false;
        if (prevPlan.HasValue)
        {
            Guid g = prevPlan.Value; prevPlan = null;
            if (ActivePlan() == High) { PowerSetActiveScheme(IntPtr.Zero, ref g); Log.Write("gaming mode: power plan restored"); }   // unless the user changed it meanwhile
        }
        foreach (var exe in closed.ToList()) Reopen(exe);
        closed.Clear();
        try { File.Delete(restoreFile); } catch { }
    }

    public static Guid? ActivePlan()
    {
        IntPtr p;
        if (PowerGetActiveScheme(IntPtr.Zero, out p) != 0) return null;
        try { return (Guid)Marshal.PtrToStructure(p, typeof(Guid)); } finally { LocalFree(p); }
    }

    static readonly int Session = Process.GetCurrentProcess().SessionId;

    // never Windows itself, security software, game launchers, store apps (can not be reopened by path) or S50
    public static bool MayClose(string exe)
    {
        if (exe.IndexOfAny(Path.GetInvalidPathChars()) >= 0) return false;
        string low = exe.ToLowerInvariant(), file = Path.GetFileName(low);
        return low.EndsWith(".exe") && exe.IndexOf('"') < 0 && !low.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows).ToLowerInvariant() + "\\")
            && !App.IsSelf(exe)
            && !low.Contains(@"\windowsapps\") && !low.Contains("webview2") && !low.Contains("bitdefender") && !Protect.Any(x => file.Contains(x));
    }

    // The "End" button: the user picks one program and confirms, so launchers and store apps are fine too.
    // Never Windows, security software, the browser part that draws S50 (other apps share its name) or S50's own files.
    static readonly string[] NeverEnd = { "bitdefender", "bdagent", "bdservicehost", "securityhealth", "msmpeng", "windows defender", "easyanticheat", "battleye", "beservice", "vgc.exe", "vgtray", "nvcontainer", "msedgewebview2" };
    public static bool MayEnd(string exe)
    {
        if (string.IsNullOrEmpty(exe) || exe.IndexOfAny(Path.GetInvalidPathChars()) >= 0) return false;
        string low = exe.ToLowerInvariant();
        return low.EndsWith(".exe") && !App.IsSelf(exe) && !NeverEnd.Any(x => low.Contains(x))
            && !low.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows).ToLowerInvariant() + "\\")
            && (App.AppDir == null || !low.StartsWith(App.AppDir.ToLowerInvariant() + "\\"));
    }

    // Ends every process with this name that the user may end. true: none of them is left.
    public static bool End(string name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        bool any = false, ok = true;
        foreach (var p in Process.GetProcessesByName(name))
            using (p)
                try
                {
                    if (p.SessionId != Session || !MayEnd(GameFinder.PathOf(p.Id))) continue;
                    any = true;
                    p.Kill();
                    if (!p.WaitForExit(1000)) ok = false;
                }
                catch { try { if (!p.HasExited) ok = false; } catch { ok = false; } }
        Log.Write("end " + name + ": " + (any && ok ? "done" : any ? "not all of it" : "nothing to end"));
        return any && ok;
    }

    static List<Process> Running(string exe)
    {
        string n = Path.GetFileNameWithoutExtension(exe);
        return Process.GetProcessesByName(n).Where(p => p.SessionId == Session && string.Equals(GameFinder.PathOf(p.Id), exe, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    static bool HasWindow(string exe) { return Running(exe).Any(p => { try { return p.MainWindowHandle != IntPtr.Zero; } catch { return false; } }); }

    // Ask nicely first. Only apps left with no window at all (tray icons) are ended; an app that keeps its
    // window open, for example to ask about unsaved work, is left running.
    static bool CloseApp(string exe)
    {
        var ps = Running(exe);
        if (ps.Count == 0) return false;
        // a normal program could not close an elevated one, so it must not get S50 to do it
        if (Log.IsAdmin && ps.Any(p => Safe.IsElevated(p.Id))) { Log.Write("gaming mode: " + Path.GetFileName(exe) + " runs as administrator, left alone"); return false; }
        foreach (var p in ps) try { p.CloseMainWindow(); } catch { }
        for (int i = 0; i < 10 && HasWindow(exe); i++) Thread.Sleep(400);
        if (HasWindow(exe)) { Log.Write("gaming mode: " + Path.GetFileName(exe) + " kept its window open, left alone"); return false; }
        foreach (var p in Running(exe)) try { p.Kill(); } catch { }
        Thread.Sleep(300);
        return Running(exe).Count == 0;
    }

    // Through the desktop shell, so the app comes back with normal rights and not as administrator like S50.
    static void Reopen(string exe)
    {
        try
        {
            if (!MayClose(exe) || !File.Exists(exe) || Running(exe).Count > 0) return;
            Safe.ShellOpen(exe);
            Log.Write("gaming mode: reopened " + Path.GetFileName(exe));
        }
        catch (Exception e) { Log.Write("gaming mode: reopen " + Path.GetFileName(exe) + ": " + e.Message); }
    }

    void SaveRestore()
    {
        try
        {
            File.WriteAllText(restoreFile, App.Json.Serialize(new Dictionary<string, object> {
                { "plan", prevPlan.HasValue ? prevPlan.Value.ToString() : "" }, { "apps", closed } }));
        }
        catch { }
    }

    void RepairAfterCrash()
    {
        try
        {
            if (!File.Exists(restoreFile)) return;
            var d = App.Json.Deserialize<Dictionary<string, object>>(File.ReadAllText(restoreFile));
            Guid g; object v;
            if (d.TryGetValue("plan", out v) && Guid.TryParse(v as string, out g)) prevPlan = g;
            if (d.TryGetValue("apps", out v) && v is IEnumerable) closed.AddRange(((IEnumerable)v).OfType<string>());
            Log.Write("gaming mode: undoing what the last run left behind");
            Restore();
        }
        catch (Exception e) { Log.Write("gaming mode: repair: " + e.Message); }
    }

    // ---------------------------------------------------------------- apps the user may choose to close
    static readonly string[] Protect = {
        "steam", "epicgames", "epicwebhelper", "eadesktop", "eabackground", "ealauncher", "upc", "ubisoft", "battle.net", "riotclient", "xbox", "gamingservices",
        "bitdefender", "bdagent", "bdservicehost", "securityhealth", "msmpeng", "nvcontainer", "nvidia", "nvsphelper", "audiodg", "rtkaud", "easyanticheat" };

    public static List<object> Closable()
    {
        var s = GameSettings.Current;
        var ram = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in Process.GetProcesses())
            using (p)
                try
                {
                    if (p.SessionId != Session) continue;
                    string exe = GameFinder.PathOf(p.Id);
                    if (exe == "" || !MayClose(exe) || GameFinder.IsGame(exe, s)) continue;
                    double cur; ram.TryGetValue(exe, out cur);
                    ram[exe] = cur + p.WorkingSet64 / 1048576.0;
                }
                catch { }
        foreach (var c in s.Close) if (!ram.ContainsKey(c)) ram[c] = 0;      // chosen earlier, not running now
        return ram.Where(kv => kv.Value >= 25 || s.Close.Contains(kv.Key)).OrderByDescending(kv => kv.Value).Take(24)
            .Select(kv => (object)new Dictionary<string, object> {
                { "path", kv.Key }, { "name", GameFinder.NiceName(kv.Key) }, { "exe", Path.GetFileName(kv.Key) }, { "ram", Math.Round(kv.Value) } }).ToList();
    }
}
