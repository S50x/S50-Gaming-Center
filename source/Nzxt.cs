// S50 Gaming Center - NZXT fan controllers and Kraken coolers on USB.
//   Hubs   : Smart Device V1 / V2, Grid+ V3, RGB & Fan Controller, Control Hub: spoken to directly, here (USB HID, no driver, no admin).
//   Kraken : X2, X3, Z3, 2023 and Elite through the classes in LibreHardwareMonitorLib.dll. Only those two classes are
//            started: turning on all of its controllers would also open serial ports and other makers' hubs.
// While NZXT CAM is open it owns these fans: S50 shows them and never writes, or the two would fight over the speed.
// These devices have no "BIOS" to go back to: they keep the last speed they were given, so S50 leaves a safe one behind.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;

class NzxtHub
{
    public const int SafeSpeed = 60;
    public readonly string Id, Name;
    public readonly int Count;
    readonly bool old;                 // Smart Device V1 and Grid+ V3: one report per fan, no speed in %
    readonly bool five;                // Control Hub: five fans, longer messages
    readonly Stream stream;
    readonly object gate = new object();
    readonly int[] rpm, duty, kind, want, off;
    readonly bool[] seen;
    DateTime lastReport = DateTime.MinValue, lastStart = DateTime.MinValue;
    volatile bool dead;
    public bool Dead { get { return dead; } }

    // number of fan channels, 0 = not a hub S50 knows
    public static int Fans(int pid)
    {
        switch (pid)
        {
            case 0x2022: return 5;                                                       // Control Hub
            case 0x1711: return 6;                                                       // Grid+ V3
            case 0x1714:                                                                 // Smart Device V1
            case 0x2006: case 0x200D: case 0x200F:                                       // Smart Device V2
            case 0x2009: case 0x200E: case 0x2010: case 0x2011:
            case 0x2019: case 0x201F: case 0x2020: return 3;                             // RGB & Fan Controller
        }
        return 0;
    }

    public NzxtHub(int pid, string id, Stream s)
    {
        Id = id; stream = s; Count = Fans(pid); old = pid == 0x1711 || pid == 0x1714; five = pid == 0x2022;
        Name = pid == 0x1711 ? "NZXT Grid+" : "NZXT";
        rpm = new int[Count]; duty = new int[Count]; kind = new int[Count]; off = new int[Count]; seen = new bool[Count];
        want = Enumerable.Repeat(-1, Count).ToArray();
    }

    public void Listen()
    {
        new Thread(() =>
        {
            var b = new byte[128];
            while (!dead)
                try { int n = stream.Read(b, 0, b.Length); if (n <= 0) dead = true; else Report(b, n); }
                catch (TimeoutException) { }
                catch { dead = true; }             // unplugged, or closed by us
        }) { IsBackground = true, Name = "nzxt" }.Start();
    }

    public void Report(byte[] b, int n)
    {
        lock (gate)
        {
            if (old)
            {
                if (n < 16 || b[0] != 0x04) return;
                int f = b[15] >> 4;
                if (f >= Count) return;
                rpm[f] = b[3] << 8 | b[4]; kind[f] = b[15] & 3; seen[f] = true;
            }
            else
            {
                if (n < 40 + Count || b[0] != 0x67 || b[1] != 0x02) return;
                for (int f = 0; f < Count; f++)
                {
                    kind[f] = b[16 + f]; rpm[f] = b[25 + f * 2] << 8 | b[24 + f * 2]; duty[f] = b[40 + f]; seen[f] = true;
                }
            }
            lastReport = DateTime.UtcNow;
        }
    }

    // find the fans and start the reports; also needed again after sleep
    void Start()
    {
        lastStart = DateTime.UtcNow;
        if (old) { Send(0x01, 0x5C); Send(0x01, 0x5D); Send(0x01, 0x59); }
        else { Send(0x60, 0x02, 0x01, 0xE8, 0x03, 0x01, 0xE8, 0x03); if (five) Send(0x66, 0x01); else Send(0x60, 0x03); }
        for (int f = 0; f < Count; f++) if (want[f] >= 0) SendSpeed(f, want[f]);
    }

    void Send(params byte[] m)
    {
        try { stream.Write(m, 0, m.Length); } catch { dead = true; throw; }
    }

    public static byte[] SpeedMessage(bool old, bool five, int fan, int pct)
    {
        if (old) return new byte[] { 0x02, 0x4D, (byte)fan, 0, (byte)pct };
        var m = new byte[five ? 8 : 6];
        m[0] = 0x62; m[1] = 0x01; m[2] = (byte)(1 << fan);
        m[3 + fan] = (byte)pct;
        return m;
    }
    void SendSpeed(int fan, int pct) { Send(SpeedMessage(old, five, fan, pct)); }

    public void Set(int fan, double pct)
    {
        int v = (int)Math.Round(Math.Max(0, Math.Min(100, pct)));
        want[fan] = v; off[fan] = 0;
        SendSpeed(fan, v);
    }

    // once a second on the sensor thread
    public void Read(HwReading r, bool cam)
    {
        var now = DateTime.UtcNow; bool silent;
        lock (gate) silent = (now - lastReport).TotalSeconds > 5;
        if (cam) { for (int f = 0; f < Count; f++) want[f] = -1; }
        else if (silent && (now - lastStart).TotalSeconds > 5) Start();
        for (int f = 0; f < Count; f++)
        {
            int speed, pct, k; bool ok;
            lock (gate) { speed = rpm[f]; pct = duty[f]; k = kind[f]; ok = seen[f]; }
            if (!ok) continue;
            // the hub forgot our speed (it does after a power loss): say it again
            if (!old && !silent && want[f] >= 0 && k != 0)
            {
                off[f] = Math.Abs(pct - want[f]) > 1 ? off[f] + 1 : 0;
                if (off[f] >= 3) { off[f] = 0; SendSpeed(f, want[f]); }
            }
            string name = Name + " fan " + (f + 1);
            if (!silent) r.AddFan(name, speed);
            r.Channels.Add(new FanChannel {
                Id = Id + "/fan/" + f, Name = name, Kind = "sys", Control = new Out { Hub = this, Fan = f }, Locked = cam,
                Rpm = silent ? (double?)null : speed, Pct = old ? (want[f] >= 0 ? (double?)want[f] : null) : pct });
        }
    }

    public void Close() { dead = true; try { stream.Dispose(); } catch { } }

    // what the fan engine calls, like LibreHardwareMonitor's IControl
    class Out
    {
        public NzxtHub Hub; public int Fan;
        public void SetSoftware(float v) { Hub.Set(Fan, v); }
        public void SetDefault() { Hub.Set(Fan, SafeSpeed); Hub.want[Fan] = -1; }
    }
}

class Nzxt
{
    class Cooler { public object Hw; public DateTime Skip; }
    static readonly int[] KrakenV2 = { 0x170E }, KrakenV3 = { 0x2007, 0x2014, 0x3008, 0x300C, 0x300E, 0x3012 };

    readonly Assembly lhm; readonly string dir; readonly object settings;
    readonly List<NzxtHub> hubs = new List<NzxtHub>();
    readonly List<Cooler> coolers = new List<Cooler>();
    readonly HashSet<string> open = new HashSet<string>();      // device paths in use
    int scans = 4;                                              // right after sign-in USB may not be ready yet
    DateTime nextScan = DateTime.MinValue, nextCam = DateTime.MinValue;
    bool cam;
    public bool CamBlocks { get { return cam && hubs.Count + coolers.Count > 0; } }

    public Nzxt(Assembly lhm, string dir, object settings) { this.lhm = lhm; this.dir = dir; this.settings = settings; }

    static bool CamRunning()
    {
        var ps = Process.GetProcessesByName("NZXT CAM");
        foreach (var p in ps) p.Dispose();
        return ps.Length > 0;
    }

    public void Read(HwReading r, StringBuilder dump)
    {
        var now = DateTime.UtcNow;
        if (now >= nextCam)
        {
            nextCam = now.AddSeconds(3);
            bool c = CamRunning();
            if (c != cam) Log.Write("nzxt: CAM is " + (c ? "open, its fans are left to it" : "closed"));
            if (c && !cam) foreach (var k in coolers) LetGo(k.Hw);
            cam = c;
        }
        if (scans > 0 && now >= nextScan)
        {
            scans--; nextScan = now.AddSeconds(15);
            try { Scan(); } catch (Exception e) { Log.Write("nzxt: " + (e.InnerException ?? e).Message); }
        }
        foreach (var h in hubs.ToList())
        {
            try { if (!h.Dead) h.Read(r, cam); } catch (Exception e) { Log.Write("nzxt: " + e.Message); }
            if (!h.Dead) continue;
            Log.Write("nzxt: " + h.Id + " is gone");
            h.Close(); hubs.Remove(h); open.Remove(h.Id); scans = 4; nextScan = now.AddSeconds(10);
        }
        foreach (var c in coolers)
        {
            if (now < c.Skip) continue;
            // it can wait seconds for an answer: do not let a silent one hold up the other fans every second
            try { Lhm.Walk(c.Hw, r, dump, cam); }
            catch (Exception e) { c.Skip = DateTime.UtcNow.AddSeconds(30); Log.Write("nzxt: kraken: " + (e.InnerException ?? e).Message); }
        }
    }

    // The older Kraken X class repeats our speed every 5 seconds until its controls are set to default, which sends nothing.
    // On the newer ones default is a command (pump 60 %), so they are left alone.
    static void LetGo(object hw)
    {
        if ((string)Prop(hw, "Name") != "NZXT Kraken X") return;
        foreach (var s in (IEnumerable)Prop(hw, "Sensors"))
            try { var c = s.GetType().GetProperty("Control").GetValue(s, null); if (c != null) c.GetType().GetMethod("SetDefault").Invoke(c, null); } catch { }
    }

    void Scan()
    {
        var hid = Assembly.LoadFrom(Path.Combine(dir, "HidSharp.dll"));
        var list = hid.GetType("HidSharp.DeviceList").GetProperty("Local").GetValue(null, null);
        var get = list.GetType().GetMethods().First(m => m.Name == "GetHidDevices" && m.GetParameters().Length == 4);
        var devices = ((IEnumerable)get.Invoke(list, new object[] { 0x1E71, null, null, null })).Cast<object>()
            .Select(d => new { Dev = d, Pid = (int)Prop(d, "ProductID"), Path = (string)Prop(d, "DevicePath") }).OrderBy(d => d.Path, StringComparer.Ordinal).ToList();
        var count = new Dictionary<int, int>();
        foreach (var d in devices)
        {
            int n; count.TryGetValue(d.Pid, out n); count[d.Pid] = n + 1;
            string id = "/nzxt/" + d.Pid.ToString("x4") + "/" + n;
            if (open.Contains(id)) continue;
            bool v2 = KrakenV2.Contains(d.Pid), v3 = KrakenV3.Contains(d.Pid);
            try
            {
                if (NzxtHub.Fans(d.Pid) > 0)
                {
                    var how = d.Dev.GetType().GetMethods().First(m => m.Name == "Open" && m.GetParameters().Length == 0 && typeof(Stream).IsAssignableFrom(m.ReturnType));
                    var h = new NzxtHub(d.Pid, id, (Stream)how.Invoke(d.Dev, null));
                    h.Listen(); hubs.Add(h);
                }
                else if (v2 || v3)
                {
                    var t = lhm.GetType("LibreHardwareMonitor.Hardware.Controller.Nzxt." + (v2 ? "KrakenV2" : "KrakenV3"), true);
                    var k = Activator.CreateInstance(t, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { d.Dev, settings }, null);
                    if (!(bool)Prop(k, "IsValid")) { Log.Write("nzxt: " + id + " did not answer"); continue; }
                    coolers.Add(new Cooler { Hw = k });
                }
                else { open.Add(id); Log.Write("nzxt: " + id + " is not a fan controller S50 knows"); continue; }
                open.Add(id); Log.Write("nzxt: " + id + " opened");
            }
            catch (Exception e) { Log.Write("nzxt: " + id + ": " + (e.InnerException ?? e).Message); }
        }
    }

    static object Prop(object o, string name) { return o.GetType().GetProperty(name).GetValue(o, null); }

    public void Close()
    {
        foreach (var h in hubs) h.Close();
        foreach (var c in coolers) try { c.Hw.GetType().GetMethod("Close").Invoke(c.Hw, null); } catch { }
        hubs.Clear(); coolers.Clear();
    }
}
