// S50 Gaming Center - hardware readings.
//   GPU  : NVIDIA NVML (nvml.dll from the driver, no admin)
//   CPU  : load from GetSystemTimes; clock of the fastest core from LibreHardwareMonitor. Without it: the average of
//          all cores from the "Processor Information" counters, which is lower because sleeping cores count too
//   Temps/fans/CPU power: LibreHardwareMonitorLib.dll in app\lib (needs admin + the PawnIO driver)
//   NZXT fan hubs and coolers: Nzxt.cs
//   RAM, disks, network, ping, top processes: plain Windows APIs
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

class Sensors
{
    public readonly object Lock = new object();
    public Dictionary<string, object> Snapshot = new Dictionary<string, object>();
    Thread fast, slow;
    volatile bool running = true;

    readonly Nvml gpu = new Nvml();
    readonly CpuReader cpu = new CpuReader();
    readonly NetReader net = new NetReader();
    readonly ProcReader procs = new ProcReader();
    readonly Lhm lhm;
    readonly FanEngine fans = new FanEngine();
    string silentReason = "";
    Dictionary<string, object> ramInfo;
    List<object> disks = new List<object>();
    List<object> topProcs = new List<object>();
    int ping = -1;

    public Sensors(string libDir)
    {
        lhm = new Lhm(Path.Combine(libDir, "LibreHardwareMonitorLib.dll"));
        ramInfo = RamInfo();
        fast = new Thread(FastLoop) { IsBackground = true, Name = "sensors-fast" };
        slow = new Thread(SlowLoop) { IsBackground = true, Name = "sensors-slow" };
        fast.Start(); slow.Start();
    }

    // Hand the fans back to the BIOS before LHM closes. Safe to call more than once.
    public void Stop()
    {
        if (!running) return;
        running = false;
        try { fast.Join(3000); } catch { }
        try { fans.ReleaseAll(); } catch { }
        lhm.Close();
        Log.Write("stopped, fans released");
    }

    void FastLoop()
    {
        int failed = 0;
        while (running)
        {
            try
            {
                var d = new Dictionary<string, object>();
                var c = cpu.Read();
                var g = gpu.Read();
                var hw = lhm.Read();
                var fs = FanSettings.Current;
                double gpuLoad = g.ContainsKey("load") ? Convert.ToDouble(g["load"]) : 0;
                silentReason = Gaming.Playing ? "" : SilentMode.Check(fs, Convert.ToDouble(c["load"]), gpuLoad);   // a gamepad does not count as input
                string preset = Gaming.FanOverride ?? fs.Preset;
                var chans = fans.Tick(hw, g.ContainsKey("temp") ? Convert.ToDouble(g["temp"]) : (double?)null, preset, silentReason != "", fs);
                d["fanCtl"] = new Dictionary<string, object> {
                    { "available", hw != null && hw.Channels.Count > 0 }, { "admin", Log.IsAdmin }, { "lhm", lhm.Error }, { "cam", lhm.CamBlocks },
                    { "preset", fs.Preset }, { "gameFans", Gaming.FanOverride ?? "" }, { "silent", silentReason }, { "emergency", fans.Emergency },
                    { "idle", Math.Round(SilentMode.IdleMinutes(), 1) }, { "channels", chans },
                    { "temps", hw != null ? (object)hw.Temps : new Dictionary<string, double>() } };
                if (hw != null)
                {
                    if (hw.CpuTemp.HasValue) c["temp"] = Math.Round(hw.CpuTemp.Value);
                    if (hw.CpuPower.HasValue) c["power"] = Math.Round(hw.CpuPower.Value);
                    if (hw.CpuClock.HasValue) c["clock"] = Math.Round(hw.CpuClock.Value);
                    if (hw.CpuFan.HasValue) c["fan"] = Math.Round(hw.CpuFan.Value);
                    // the header the user marked as the CPU's cooling, when the board has no CPU fan turning
                    if (!(hw.CpuFan > 0)) foreach (var ch in hw.Channels) if ((ch.Kind == "aio" || ch.Kind == "cpu") && ch.Rpm > 0) { c["fan"] = Math.Round(ch.Rpm.Value); break; }
                    d["fans"] = hw.Fans;
                    d["hwSource"] = hw.Source;
                }
                else d["hwSource"] = "";
                d["cpu"] = c;
                d["need"] = hw != null && hw.CpuTemp.HasValue ? "" : lhm.Need();
                d["gpu"] = g;
                d["ram"] = Ram();
                var n = net.Read();
                n["ping"] = ping;
                d["net"] = n;
                lock (Lock) { d["disks"] = disks; d["procs"] = topProcs; }
                d["lhmError"] = lhm.Error;
                d["time"] = DateTime.Now.ToString("HH:mm");
                lock (Lock) Snapshot = d;
                failed = 0;
            }
            catch (Exception e)
            {
                // never leave the fans at an old speed while nothing watches the temperature
                if (++failed == 5) { Log.Write("sensors: " + e.Message); try { fans.ReleaseAll(); } catch { } }
            }
            Thread.Sleep(1000);
        }
    }

    void SlowLoop()
    {
        int tick = 0;
        while (running)
        {
            try
            {
                var p = procs.Read(gpu.PerProcessGpu());
                var dk = Disks();
                lock (Lock) { topProcs = p; disks = dk; }
                if (tick % 3 == 0) ping = Ping("1.1.1.1");
            }
            catch (Exception e) { Trace.WriteLine(e); }
            tick++;
            Thread.Sleep(2000);
        }
    }

    static int Ping(string host)
    {
        try
        {
            using (var p = new Ping())
            {
                var r = p.Send(host, 1000);
                return r.Status == IPStatus.Success ? (int)r.RoundtripTime : -1;
            }
        }
        catch { return -1; }
    }

    // ---------------------------------------------------------------- RAM
    [StructLayout(LayoutKind.Sequential)]
    struct MEMSTATUS
    {
        public uint len, load; public ulong total, avail, totalPage, availPage, totalVirt, availVirt, availExt;
    }
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEMSTATUS m);

    Dictionary<string, object> Ram()
    {
        var m = new MEMSTATUS { len = (uint)Marshal.SizeOf(typeof(MEMSTATUS)) };
        GlobalMemoryStatusEx(ref m);
        var d = new Dictionary<string, object>(ramInfo);
        d["load"] = m.load;
        d["total"] = Math.Round(m.total / 1073741824.0, 1);
        d["used"] = Math.Round((m.total - m.avail) / 1073741824.0, 1);
        return d;
    }

    static Dictionary<string, object> RamInfo()
    {
        var d = new Dictionary<string, object> { { "speed", 0 }, { "type", "" }, { "sticks", 0 } };
        try
        {
            using (var s = new System.Management.ManagementObjectSearcher("SELECT ConfiguredClockSpeed, SMBIOSMemoryType FROM Win32_PhysicalMemory"))
            {
                int n = 0, speed = 0, type = 0;
                foreach (var o in s.Get())
                {
                    n++;
                    speed = Math.Max(speed, Convert.ToInt32(o["ConfiguredClockSpeed"] ?? 0));
                    type = Convert.ToInt32(o["SMBIOSMemoryType"] ?? 0);
                }
                d["sticks"] = n; d["speed"] = speed;
                d["type"] = type == 34 ? "DDR5" : type == 26 ? "DDR4" : type == 35 ? "LPDDR5" : "DDR";
            }
        }
        catch { }
        return d;
    }

    // ---------------------------------------------------------------- disks
    static List<object> Disks()
    {
        var list = new List<object>();
        foreach (var di in DriveInfo.GetDrives())
        {
            try
            {
                if (di.DriveType != DriveType.Fixed || !di.IsReady || di.TotalSize < 8L * 1073741824) continue;
                list.Add(new Dictionary<string, object> {
                    { "name", di.Name.TrimEnd('\\') }, { "label", di.VolumeLabel },
                    { "used", Math.Round((di.TotalSize - di.TotalFreeSpace) / 1073741824.0) },
                    { "total", Math.Round(di.TotalSize / 1073741824.0) } });
            }
            catch { }
        }
        return list;
    }
}

// ==================================================================== CPU (no driver)
class CpuReader
{
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    long lIdle, lKernel, lUser;
    PerformanceCounter perf, freq;
    readonly string name;
    readonly int cores, threads, maxMhz;

    public CpuReader()
    {
        GetSystemTimes(out lIdle, out lKernel, out lUser);
        try
        {
            perf = new PerformanceCounter("Processor Information", "% Processor Performance", "_Total", true);
            freq = new PerformanceCounter("Processor Information", "Processor Frequency", "_Total", true);
            perf.NextValue();
        }
        catch { perf = null; }
        name = ""; cores = 0; threads = Environment.ProcessorCount; maxMhz = 0;
        try
        {
            using (var s = new System.Management.ManagementObjectSearcher("SELECT Name, NumberOfCores, MaxClockSpeed FROM Win32_Processor"))
                foreach (var o in s.Get())
                {
                    name = (o["Name"] ?? "").ToString().Trim();
                    cores = Convert.ToInt32(o["NumberOfCores"]);
                    maxMhz = Convert.ToInt32(o["MaxClockSpeed"]);
                }
        }
        catch { }
    }

    public Dictionary<string, object> Read()
    {
        long i, k, u;
        GetSystemTimes(out i, out k, out u);
        long di = i - lIdle, dt = (k - lKernel) + (u - lUser);
        lIdle = i; lKernel = k; lUser = u;
        double load = dt > 0 ? Math.Max(0, Math.Min(100, 100.0 * (dt - di) / dt)) : 0;
        var d = new Dictionary<string, object> {
            { "name", ShortName(name) }, { "cores", cores }, { "threads", threads }, { "load", Math.Round(load) } };
        if (perf != null)
        {
            try { d["clock"] = Math.Round(freq.NextValue() * perf.NextValue() / 100.0); } catch { }
        }
        d["maxClock"] = maxMhz > 0 ? Math.Round(maxMhz * 1.15) : 5500;
        return d;
    }

    static string ShortName(string n)
    {
        int at = n.IndexOf(" Processor", StringComparison.OrdinalIgnoreCase);
        if (at > 0) n = n.Substring(0, at);
        n = n.Replace("AMD ", "").Replace("(R)", "").Replace("(TM)", "");
        int core = n.IndexOf("-Core", StringComparison.OrdinalIgnoreCase);
        if (core > 0) { int sp = n.LastIndexOf(' ', core); if (sp > 0) n = n.Substring(0, sp); }
        return n.Trim();
    }
}

// ==================================================================== NVIDIA NVML
class Nvml
{
    [StructLayout(LayoutKind.Sequential)] struct Util { public uint gpu, memory; }
    [StructLayout(LayoutKind.Sequential)] struct Mem { public ulong total, free, used; }
    [StructLayout(LayoutKind.Sequential)]
    struct ProcSample { public uint pid; public ulong timeStamp; public uint smUtil, memUtil, encUtil, decUtil; }

    [DllImport("nvml.dll")] static extern int nvmlInit_v2();
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetHandleByIndex_v2(uint i, out IntPtr dev);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetName(IntPtr dev, StringBuilder name, uint len);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetTemperature(IntPtr dev, int sensor, out uint t);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetUtilizationRates(IntPtr dev, out Util u);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetClockInfo(IntPtr dev, int type, out uint mhz);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetMaxClockInfo(IntPtr dev, int type, out uint mhz);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetPowerUsage(IntPtr dev, out uint mw);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetEnforcedPowerLimit(IntPtr dev, out uint mw);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetFanSpeed(IntPtr dev, out uint pct);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetMemoryInfo(IntPtr dev, out Mem m);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetProcessUtilization(IntPtr dev, [Out] ProcSample[] s, ref uint n, ulong since);

    IntPtr dev;
    bool ok;
    string name = "";
    uint maxClock;
    ulong lastProcTs;

    public Nvml()
    {
        try
        {
            ok = nvmlInit_v2() == 0 && nvmlDeviceGetHandleByIndex_v2(0, out dev) == 0;
            if (ok)
            {
                var sb = new StringBuilder(96);
                nvmlDeviceGetName(dev, sb, 96);
                name = sb.ToString().Replace("NVIDIA ", "").Replace("GeForce ", "");
                nvmlDeviceGetMaxClockInfo(dev, 0, out maxClock);
            }
        }
        catch { ok = false; }
    }

    public Dictionary<string, object> Read()
    {
        var d = new Dictionary<string, object> { { "name", name }, { "ok", ok } };
        if (!ok) return d;
        uint v; Util u; Mem m;
        if (nvmlDeviceGetTemperature(dev, 0, out v) == 0) d["temp"] = v;
        if (nvmlDeviceGetUtilizationRates(dev, out u) == 0) d["load"] = u.gpu;
        if (nvmlDeviceGetClockInfo(dev, 0, out v) == 0) d["clock"] = v;
        if (nvmlDeviceGetClockInfo(dev, 2, out v) == 0) d["memClock"] = v;
        if (nvmlDeviceGetPowerUsage(dev, out v) == 0) d["power"] = Math.Round(v / 1000.0);
        if (nvmlDeviceGetEnforcedPowerLimit(dev, out v) == 0) d["powerLimit"] = Math.Round(v / 1000.0);
        if (nvmlDeviceGetFanSpeed(dev, out v) == 0) d["fan"] = v;
        if (nvmlDeviceGetMemoryInfo(dev, out m) == 0)
        {
            d["vramUsed"] = Math.Round(m.used / 1073741824.0, 1);
            d["vramTotal"] = Math.Round(m.total / 1073741824.0);
        }
        d["maxClock"] = maxClock > 0 ? maxClock : 3000;
        return d;
    }

    // pid -> GPU % (SM utilisation) over the last couple of seconds
    public Dictionary<int, double> PerProcessGpu()
    {
        var r = new Dictionary<int, double>();
        if (!ok) return r;
        try
        {
            uint n = 0;
            nvmlDeviceGetProcessUtilization(dev, null, ref n, lastProcTs);
            if (n == 0) return r;
            var s = new ProcSample[n + 8];
            n = (uint)s.Length;
            if (nvmlDeviceGetProcessUtilization(dev, s, ref n, lastProcTs) != 0) return r;
            for (int i = 0; i < n; i++)
            {
                int pid = (int)s[i].pid;
                double cur; r.TryGetValue(pid, out cur);
                r[pid] = Math.Max(cur, s[i].smUtil);
                if (s[i].timeStamp > lastProcTs) lastProcTs = s[i].timeStamp;
            }
        }
        catch { }
        return r;
    }
}

// ==================================================================== network
class NetReader
{
    long lastRx, lastTx;
    DateTime last = DateTime.MinValue;

    public Dictionary<string, object> Read()
    {
        long rx = 0, tx = 0;
        foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (ni.OperationalStatus != OperationalStatus.Up) continue;
            if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback || ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
            string n = (ni.Description + ni.Name).ToLowerInvariant();
            if (n.Contains("virtual") || n.Contains("hyper-v") || n.Contains("vethernet") || n.Contains("wsl") || n.Contains("bluetooth")) continue;
            try { var s = ni.GetIPStatistics(); rx += s.BytesReceived; tx += s.BytesSent; } catch { }
        }
        var now = DateTime.UtcNow;
        double secs = (now - last).TotalSeconds;
        var d = new Dictionary<string, object> { { "down", 0.0 }, { "up", 0.0 } };
        if (last != DateTime.MinValue && secs > 0.2)
        {
            d["down"] = Math.Max(0, (rx - lastRx) / secs);
            d["up"] = Math.Max(0, (tx - lastTx) / secs);
        }
        lastRx = rx; lastTx = tx; last = now;
        return d;
    }
}

// ==================================================================== top processes
class ProcReader
{
    Dictionary<int, TimeSpan> lastCpu = new Dictionary<int, TimeSpan>();
    DateTime last = DateTime.UtcNow;
    static readonly HashSet<string> Skip = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Idle", "Memory Compression", "Registry", "Secure System" };

    public List<object> Read(Dictionary<int, double> gpuByPid)
    {
        var now = DateTime.UtcNow;
        double wall = (now - last).TotalMilliseconds * Environment.ProcessorCount;
        last = now;
        var cur = new Dictionary<int, TimeSpan>();
        var groups = new Dictionary<string, double[]>(StringComparer.OrdinalIgnoreCase);   // cpu, gpu, ram
        var pid = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in Process.GetProcesses())
        {
            try
            {
                if (Skip.Contains(p.ProcessName)) continue;
                double cpuPct = 0;
                try
                {
                    var t = p.TotalProcessorTime;
                    cur[p.Id] = t;
                    TimeSpan prev;
                    if (lastCpu.TryGetValue(p.Id, out prev) && wall > 0) cpuPct = (t - prev).TotalMilliseconds / wall * 100;
                }
                catch { }
                double g; gpuByPid.TryGetValue(p.Id, out g);
                double[] a;
                if (!groups.TryGetValue(p.ProcessName, out a)) { groups[p.ProcessName] = a = new double[3]; pid[p.ProcessName] = p.Id; }
                a[0] += cpuPct; a[1] += g; a[2] += p.WorkingSet64 / 1048576.0;
            }
            catch { }
            finally { p.Dispose(); }
        }
        lastCpu = cur;
        return groups.OrderByDescending(kv => kv.Value[0] * 1000 + kv.Value[1] * 1000 + kv.Value[2] / 100).Take(30)
            .Select(kv => (object)new Dictionary<string, object> {
                { "name", kv.Key }, { "cpu", Math.Round(kv.Value[0], 1) }, { "gpu", Math.Round(kv.Value[1]) }, { "ram", Math.Round(kv.Value[2]) },
                { "end", Gaming.MayEnd(GameFinder.PathOf(pid[kv.Key])) } })
            .ToList();
    }
}

// ==================================================================== temps / fans from a hardware monitor
class HwReading
{
    public string Source;
    public double? CpuTemp, CpuPower, CpuFan, CpuClock;
    public List<object> Fans = new List<object>();
    public List<FanChannel> Channels = new List<FanChannel>();
    public Dictionary<string, double> Temps = new Dictionary<string, double>();

    int tempRank;

    // AMD calls it "Core (Tctl/Tdie)"; Intel "CPU Package" (2011 and later) with "Core Max", older ones only have
    // "CPU Core #1"... A CPU too new for the library has none of these: then the motherboard's own CPU sensor is used.
    // "CPU Core #1 Distance to TjMax" counts down to the limit and is not a temperature.
    public void AddCpuTemp(string name, double t, bool board)
    {
        if (!(t > 0 && t < 150)) return;
        int rank = board ? (name == "CPU" || name == "CPU Core" || name == "CPU Package" || name == "CPU (PECI)" ? 1 : 0)
            : name.StartsWith("Core (Tctl/Tdie)") ? 6 : name.Contains("Tctl") ? 5 : name == "CPU Package" ? 4 : name == "Core Max" || name == "CPU Cores" ? 3 : IsCore(name) ? 2 : 0;
        if (rank == 0 || rank < tempRank || (rank == tempRank && !(rank == 2 && t > CpuTemp))) return;
        CpuTemp = t; tempRank = rank;
    }

    // AMD "Core #3", Intel "CPU Core #3", 12th generation and later "P-Core #3" and "E-Core #3", one core "CPU Core"
    static bool IsCore(string name) { return System.Text.RegularExpressions.Regex.IsMatch(name, @"^((CPU |P-|E-)?Core #\d+|CPU Core)$"); }

    // "Core #3" is a core's real clock; "Core #3 (Effective)" and "Cores (Average)" are averages
    public void AddClock(string name, double mhz)
    {
        if (IsCore(name) && mhz > 0 && mhz < 10000 && !(CpuClock >= mhz)) CpuClock = mhz;
    }

    public void AddFan(string name, double rpm)
    {
        Fans.Add(new Dictionary<string, object> { { "name", name }, { "rpm", Math.Round(rpm) } });
        string n = name.ToLowerInvariant();
        if (!CpuFan.HasValue && (n == "cpu" || n.StartsWith("cpu fan") || n == "fan #1" || n.Contains("cpu_fan"))) CpuFan = rpm;
    }
}

// LibreHardwareMonitorLib.dll, loaded by reflection so the app builds and runs without it.
class Lhm
{
    object computer;
    readonly string dll;
    bool tried, dumped, pawnAtStart;
    Nzxt nzxt;
    DateTime pawnChecked; bool pawn;
    public string Error = "missing";

    // Only remember the path here: Computer.Open() scans the SMBus, Super I/O and disks and can take
    // several seconds, so it runs on the sensor thread (first Read), never before the window opens.
    public Lhm(string path) { dll = path; }

    public bool CamBlocks { get { return nzxt != null && nzxt.CamBlocks; } }

    static bool PawnInstalled()
    {
        foreach (var view in new[] { Microsoft.Win32.RegistryView.Registry64, Microsoft.Win32.RegistryView.Registry32 })
            try
            {
                using (var root = Microsoft.Win32.RegistryKey.OpenBaseKey(Microsoft.Win32.RegistryHive.LocalMachine, view))
                using (var k = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO"))
                    if (k != null) return true;
            }
            catch { }
        return false;
    }

    // why there is no CPU temperature: admin | pawnio (not installed) | restart (installed while S50 was open) | "" (not known)
    public string Need()
    {
        if (!Log.IsAdmin) return "admin";
        if (DateTime.UtcNow - pawnChecked > TimeSpan.FromSeconds(5)) { pawnChecked = DateTime.UtcNow; pawn = PawnInstalled(); }
        return !pawn ? "pawnio" : !pawnAtStart ? "restart" : "";
    }

    void Init()
    {
        tried = true; pawnAtStart = PawnInstalled();
        if (!File.Exists(dll)) return;
        string dir = Path.GetDirectoryName(dll);
        // resolve LHM's dependencies from app\lib by simple name (e.g. BlackSharp.Core 1.0.4 -> the 1.0.7 we ship)
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
        {
            string f = Path.Combine(dir, new AssemblyName(e.Name).Name + ".dll");
            return File.Exists(f) ? Assembly.LoadFrom(f) : null;
        };
        try
        {
            var sw = Stopwatch.StartNew();
            var asm = Assembly.LoadFrom(dll);
            var t = asm.GetType("LibreHardwareMonitor.Hardware.Computer");
            computer = Activator.CreateInstance(t);
            t.GetProperty("IsCpuEnabled").SetValue(computer, true, null);
            t.GetProperty("IsMotherboardEnabled").SetValue(computer, true, null);
            t.GetProperty("IsGpuEnabled").SetValue(computer, true, null);
            t.GetMethod("Open", Type.EmptyTypes).Invoke(computer, null);
            Error = "";
            Log.Write("LHM opened in " + sw.ElapsedMilliseconds + " ms, admin=" + Log.IsAdmin + ", PawnIO=" + pawnAtStart);
            nzxt = new Nzxt(asm, dir, t.GetField("_settings", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(computer));
        }
        catch (Exception e) { computer = null; Error = (e.InnerException ?? e).Message; Log.Write("LHM failed: " + (e.InnerException ?? e)); }
    }

    public void Close()
    {
        if (nzxt != null) nzxt.Close();
        try { if (computer != null) computer.GetType().GetMethod("Close").Invoke(computer, null); } catch { }
    }

    public HwReading Read()
    {
        if (!tried) Init();
        if (computer == null) return null;
        try
        {
            var r = new HwReading { Source = "LibreHardwareMonitor" };
            var dump = dumped ? null : new StringBuilder("LHM sensors:\r\n");
            foreach (var hw in (IEnumerable)computer.GetType().GetProperty("Hardware").GetValue(computer, null))
                Walk(hw, r, dump, false);
            if (nzxt != null) nzxt.Read(r, dump);
            if (dump != null) { dumped = true; Log.Write(dump.ToString()); }
            return r.CpuTemp.HasValue || r.Fans.Count > 0 || r.Channels.Count > 0 ? r : null;
        }
        catch (Exception e) { Log.Write("LHM read: " + e.Message); return null; }
    }

    public static void Walk(object hw, HwReading r, StringBuilder dump, bool locked)
    {
        var t = hw.GetType();
        t.GetMethod("Update").Invoke(hw, null);
        string hwType = t.GetProperty("HardwareType").GetValue(hw, null).ToString();
        string hwName = (string)t.GetProperty("Name").GetValue(hw, null);
        if (dump != null) dump.AppendLine("[" + hwType + "] " + hwName);
        var fanRpm = new Dictionary<int, double>();
        var ctl = new List<object[]>();   // index, name, control, value
        bool gpu = hwType.StartsWith("Gpu"), cooler = hwType == "Cooler";   // cooler: a Kraken, from Nzxt.cs
        foreach (var s in (IEnumerable)t.GetProperty("Sensors").GetValue(hw, null))
        {
            var st = s.GetType();
            string type = st.GetProperty("SensorType").GetValue(s, null).ToString();
            string name = (string)st.GetProperty("Name").GetValue(s, null);
            int index = (int)st.GetProperty("Index").GetValue(s, null);
            var val = (float?)st.GetProperty("Value").GetValue(s, null);
            if (dump != null) dump.AppendLine("   " + type + " | " + name + " = " + (val.HasValue ? val.Value.ToString("0.##") : "null"));
            if (type == "Control" && (hwType == "SuperIO" || gpu || cooler))
            {
                var c = st.GetProperty("Control").GetValue(s, null);
                if (c != null) ctl.Add(new object[] { index, name, c, val, st.GetProperty("Identifier").GetValue(s, null).ToString() });
                continue;
            }
            if (!val.HasValue) continue;
            if (hwType == "Cpu" && type == "Temperature") r.AddCpuTemp(name, val.Value, false);
            else if (hwType == "Cpu" && type == "Power" && (name == "Package" || name == "CPU Package")) r.CpuPower = val.Value;
            else if (hwType == "Cpu" && type == "Clock") r.AddClock(name, val.Value);
            else if ((hwType == "SuperIO" || gpu || cooler) && type == "Fan")
            {
                fanRpm[index] = val.Value;
                if (!gpu) r.AddFan(cooler ? hwName + " " + name.ToLowerInvariant() : name, val.Value);
                if (cooler && name == "Fans" && !(r.CpuFan > 0)) r.CpuFan = val.Value;
            }
            else if (cooler && type == "Temperature" && name == "Liquid") r.Temps["liquid"] = val.Value;
            else if (hwType == "SuperIO" && type == "Temperature")
            {
                r.AddCpuTemp(name, val.Value, true);
                string k = name == "System" ? "system" : name == "VRM MOS" ? "vrm" : name == "Chipset" ? "chipset" : null;
                if (k != null) r.Temps[k] = val.Value;
            }
        }
        foreach (var c in ctl)
        {
            int idx = (int)c[0]; string name = (string)c[1]; double rpm;
            string n = name.ToLowerInvariant();
            r.Channels.Add(new FanChannel {
                Id = (string)c[4], Name = gpu ? "GPU " + name.Replace("GPU ", "") : cooler ? hwName + " " + n.Replace(" control", "") : name, Control = c[2],
                // these keep the last speed for good; the older Kraken X goes back to its own curve by itself
                Safe = cooler && hwName != "NZXT Kraken X" ? (n.Contains("pump") ? 80 : NzxtHub.SafeSpeed) : (double?)null, Locked = locked,
                Kind = gpu ? "gpu" : n.StartsWith("cpu") || (cooler && n.StartsWith("fans")) ? "cpu" : n.Contains("pump") ? "pump" : "sys",
                Pct = (float?)c[3], Rpm = fanRpm.TryGetValue(idx, out rpm) ? rpm : (double?)null });
        }
        foreach (var sub in (IEnumerable)t.GetProperty("SubHardware").GetValue(hw, null)) Walk(sub, r, dump, locked);
    }
}

// small log next to the config: log.txt in Safe.Data (kept under ~200 KB)
static class Log
{
    static readonly object gate = new object();
    public static readonly bool IsAdmin = new System.Security.Principal.WindowsPrincipal(
        System.Security.Principal.WindowsIdentity.GetCurrent()).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
    public static void Write(string msg)
    {
        try
        {
            lock (gate)
            {
                string f = Path.Combine(Safe.Data, "log.txt");
                if (File.Exists(f) && new FileInfo(f).Length > 200 * 1024) File.Delete(f);
                File.AppendAllText(f, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + msg + "\r\n");
            }
        }
        catch { }
    }
}