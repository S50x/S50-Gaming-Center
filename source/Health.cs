// S50 Gaming Center - alerts, and the one-second loop that feeds energy, dust and alerts.
//   critical (sound + red overlay tile): CPU / GPU too hot, CPU fan or pump stopped
//   notices: drive nearly full / failing / hot, cooling got worse (dust), new NVIDIA driver
// History is in %ProgramData%\S50GamingCenter\alerts.json, which is also what stops the same alert repeating after a restart.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

class AlertSettings
{
    public bool Enabled = true, Sound = true, Report = true, Drives = true, Dust = true, Driver = true, Self = true;
    public double Cpu = 90, Gpu = 85;
    public static volatile AlertSettings Current = new AlertSettings();

    public static AlertSettings From(Dictionary<string, object> d)
    {
        var s = new AlertSettings();
        s.Enabled = Js.Bool(d, "enabled", true); s.Sound = Js.Bool(d, "sound", true); s.Report = Js.Bool(d, "report", true);
        s.Drives = Js.Bool(d, "drives", true); s.Dust = Js.Bool(d, "dust", true); s.Driver = Js.Bool(d, "driver", true); s.Self = Js.Bool(d, "self", true);
        s.Cpu = Math.Max(60, Math.Min(100, Js.Num(d, "cpu") ?? 90)); s.Gpu = Math.Max(60, Math.Min(95, Js.Num(d, "gpu") ?? 85));
        return s;
    }
}

class Alerts
{
    class Watch { public int On, Off; public bool Active; }

    readonly string file;
    readonly object gate = new object();
    readonly Dictionary<string, Watch> watches = new Dictionary<string, Watch>();
    readonly Dictionary<string, int> spinning = new Dictionary<string, int>();      // fan id -> seconds seen turning
    readonly List<Dictionary<string, object>> log = new List<Dictionary<string, object>>();
    readonly Action<string, string, bool> notify;                                   // key, value, critical

    public Alerts(string dataDir, Action<string, string, bool> notifier)
    {
        file = Path.Combine(dataDir, "alerts.json"); notify = notifier;
        log.AddRange(Js.List(Js.Load(file), "log"));
    }

    // on/off are counted in ticks (seconds), so a one-second spike never alerts
    void Check(string key, bool bad, bool good, string value, bool critical, TimeSpan cooldown, int hold, DateTime now)
    {
        Watch w;
        if (!watches.TryGetValue(key, out w)) watches[key] = w = new Watch();
        w.On = bad ? w.On + 1 : 0; w.Off = good ? w.Off + 1 : 0;
        if (w.Active) { if (w.Off >= hold) w.Active = false; return; }
        if (w.On < hold) return;
        w.Active = true;
        if (Recent(key, cooldown, now)) return;
        lock (gate)
        {
            log.Insert(0, new Dictionary<string, object> { { "k", key }, { "v", value }, { "t", now.ToString("s") }, { "c", critical } });
            if (log.Count > 50) log.RemoveRange(50, log.Count - 50);
            Js.Save(file, new Dictionary<string, object> { { "log", log } });
        }
        Log.Write("alert: " + key + " " + value);
        notify(key, value, critical);
    }

    bool Recent(string key, TimeSpan cooldown, DateTime now)
    {
        lock (gate)
            foreach (var a in log)
            {
                DateTime t;
                if (Js.Str(a, "k") == key && DateTime.TryParse(Js.Str(a, "t"), out t)) return now - t < cooldown;
            }
        return false;
    }

    public void Tick(Dictionary<string, object> hw, Dictionary<string, object> dust, List<Dictionary<string, object>> drives, string newDriver, string newApp, AlertSettings s, DateTime now)
    {
        if (!s.Enabled) { watches.Clear(); critical = new List<object>(); return; }
        var ten = TimeSpan.FromMinutes(10); var week = TimeSpan.FromDays(7);
        double? ct = Js.Num(Js.Obj(hw, "cpu"), "temp"), gt = Js.Num(Js.Obj(hw, "gpu"), "temp");
        Check("cpuHot", ct >= s.Cpu, !(ct >= s.Cpu - 5), ct + "°", true, ten, 10, now);
        Check("gpuHot", gt >= s.Gpu, !(gt >= s.Gpu - 5), gt + "°", true, ten, 10, now);

        // only the CPU fan and the pump: case and graphics card fans may stop on purpose
        var fc = Js.Obj(hw, "fanCtl"); object chans;
        if (fc != null && fc.TryGetValue("channels", out chans) && chans is IEnumerable)
            foreach (var ch in ((IEnumerable)chans).OfType<Dictionary<string, object>>())
            {
                string kind = Js.Str(ch, "kind"), id = Js.Str(ch, "id"); double? rpm = Js.Num(ch, "rpm");
                if ((kind != "cpu" && kind != "pump" && kind != "aio") || id == null || !rpm.HasValue) continue;
                int n; spinning.TryGetValue(id, out n);
                if (rpm > 300) spinning[id] = n + 1;
                Check("fan:" + id, n >= 60 && rpm < 50, rpm > 300, Js.Str(ch, "name"), true, ten, 10, now);
            }

        if (s.Drives && drives != null)
            foreach (var d in drives)
            {
                string name = Js.Str(d, "name") ?? "", n = name + "#" + Js.Num(d, "n");
                double health = Js.Num(d, "health") ?? 0, life = Js.Num(d, "life") ?? 100, t = Js.Num(d, "temp") ?? 0;
                Check("driveBad:" + n, health == 1 || health == 2 || life <= 10, health == 0 && life > 10, name, false, week, 10, now);
                Check("driveHot:" + n, t >= 75, t < 68, name + " " + t + "°", false, TimeSpan.FromHours(1), 10, now);
                foreach (var v in Js.List(d, "vols"))
                {
                    double free = Js.Num(v, "free") ?? 0, total = Js.Num(v, "total") ?? 0;
                    bool full = total > 0 && (free < 15 || free < total * 0.05);
                    Check("driveFull:" + Js.Str(v, "l"), full, !full, Js.Str(v, "l") + " " + Math.Round(free) + " GB", false, week, 10, now);
                }
            }
        if (s.Dust && dust != null)
            foreach (var k in new[] { "gpu", "cpu" })
            {
                var u = Js.Obj(dust, k); string st = Js.Str(u, "state");
                Check("dust:" + k, st == "dusty", st != "dusty", "+" + Js.Num(u, "deg") + "°", false, week, 10, now);
            }
        if (s.Driver && !string.IsNullOrEmpty(newDriver)) Check("driver:" + newDriver, true, false, newDriver, false, TimeSpan.FromDays(3650), 10, now);
        if (s.Self && !string.IsNullOrEmpty(newApp)) Check("app:" + newApp, true, false, newApp, false, TimeSpan.FromDays(3650), 10, now);
        critical = watches.Where(w => w.Value.Active && (w.Key.EndsWith("Hot") || w.Key.StartsWith("fan:"))).Select(w => (object)w.Key).ToList();
    }

    volatile List<object> critical = new List<object>();      // read by the overlay on the UI thread
    public List<object> ActiveCritical() { return critical; }
    public List<object> Out() { lock (gate) return log.Take(20).Select(x => (object)x).ToList(); }
    public void Clear() { lock (gate) { foreach (var a in log) a["seen"] = true; Js.Save(file, new Dictionary<string, object> { { "log", log } }); } }

    // notification text (the page has its own copy for the list)
    public static string Title(string key)
    {
        string k = key.Split(':')[0];
        switch (k)
        {
            case "cpuHot": return App.Tr("المعالج حار", "The CPU is hot");
            case "gpuHot": return App.Tr("كرت الشاشة حار", "The graphics card is hot");
            case "fan": return App.Tr("مروحة وقفت", "A fan has stopped");
            case "driveBad": return App.Tr("هارد يحتاج انتباه", "A drive needs attention");
            case "driveHot": return App.Tr("هارد حار", "A drive is hot");
            case "driveFull": return App.Tr("المساحة قربت تخلص", "A drive is almost full");
            case "dust": return App.Tr("التبريد صار أضعف", "Cooling has got weaker");
            case "app": return App.Tr("تحديث لـ S50", "S50 update");
            case "driver": return App.Tr("تعريف NVIDIA جديد", "New NVIDIA driver");
        }
        return App.Name;
    }
    public static string Body(string key, string v)
    {
        string k = key.Split(':')[0];
        switch (k)
        {
            case "cpuHot": case "gpuHot": return v + "  " + App.Tr("شف المراوح وتهوية الكيسة.", "Check the fans and the case airflow.");
            case "fan": return v + "  " + App.Tr("ما عاد يدور. شفها قبل ما تكمل لعب.", "is no longer turning. Check it before you go on playing.");
            case "driveBad": return v + "  " + App.Tr("انسخ ملفاتك المهمة لمكان ثاني.", "Copy important files somewhere else.");
            case "driveFull": return v + "  " + App.Tr("باقي.", "left.");
            case "dust": return v + "  " + App.Tr("عن أول، بنفس الضغط. غالبًا يحتاج تنظيف.", "compared with before, at the same load. It probably needs cleaning.");
            case "app": case "driver": return v + "  " + App.Tr("متوفر. التفاصيل في الإعدادات.", "is available. Details are in Settings.");
        }
        return v;
    }
}

// Everything slow or once-a-second that is not a sensor: its own two threads, so a sleeping hard drive or a slow
// website never delays the fans.
class Monitor50
{
    public static Monitor50 Current;
    public readonly EnergyMeter Energy;
    public readonly DustDetector Dust;
    public readonly Alerts Alerts;
    public readonly Updater Updates;
    readonly DriveSpeeds speeds = new DriveSpeeds();
    readonly Thread fast, slow;
    readonly AutoResetEvent wake = new AutoResetEvent(false);
    volatile bool running = true;
    volatile List<Dictionary<string, object>> drives;
    volatile List<object> io = new List<object>();
    volatile Dictionary<string, object> dust = new Dictionary<string, object>();
    volatile Dictionary<string, object> driver = new Dictionary<string, object>();
    volatile bool checkDriver, checkApp;

    public Monitor50(string dataDir, Action<string, string, bool> notify)
    {
        Current = this;
        Energy = new EnergyMeter(dataDir); Dust = new DustDetector(dataDir); Alerts = new Alerts(dataDir, notify);
        dust = Dust.Status();
        Updates = new Updater(App.Root, App.Version);
        fast = new Thread(Fast) { IsBackground = true, Name = "monitor" };
        slow = new Thread(Slow) { IsBackground = true, Name = "monitor-slow" };
        fast.Start(); slow.Start();
    }

    public void Stop()
    {
        if (!running) return;
        running = false; wake.Set();
        try { fast.Join(3000); } catch { }
        Energy.Save();
    }

    void Fast()
    {
        int n = 0;
        object seen = null;
        while (running)
        {
            try
            {
                Dictionary<string, object> hw;
                lock (App.Sensors.Lock) hw = App.Sensors.Snapshot;
                if (hw.Count > 0 && !ReferenceEquals(hw, seen))       // never count the same reading twice
                {
                    seen = hw;
                    var now = DateTime.Now;
                    Energy.Tick(hw, Gaming.Playing, now);
                    Dust.Tick(hw, now);
                    if (n % 30 == 0) dust = Dust.Status();
                    Alerts.Tick(hw, dust, drives, Js.Bool(driver, "newer", false) ? Js.Str(driver, "latest") : "",
                        Js.Str(Updates.Status(), "state") == "newer" ? Js.Str(Updates.Status(), "latest") : "", AlertSettings.Current, now);
                }
                if (n % 2 == 0) io = speeds.Read();
            }
            catch (Exception e) { Log.Write("monitor: " + e.Message); }
            n++;
            Thread.Sleep(1000);
        }
    }

    void Slow()
    {
        DateTime nextDriver = DateTime.UtcNow.AddMinutes(1), nextApp = nextDriver;
        while (running)
        {
            try { drives = DriveInfo50.Read(); } catch (Exception e) { Log.Write("drives: " + e.Message); if (drives == null) drives = new List<Dictionary<string, object>>(); }
            if (checkDriver || (AlertSettings.Current.Driver && DateTime.UtcNow >= nextDriver))
            {
                checkDriver = false; nextDriver = DateTime.UtcNow.AddHours(24);
                driver = NvidiaDriver.Check();
            }
            if (checkApp || (AlertSettings.Current.Self && DateTime.UtcNow >= nextApp))
            {
                checkApp = false; nextApp = DateTime.UtcNow.AddHours(24);
                Updates.Check();
                if (Js.Str(Updates.Status(), "state") == "error") nextApp = DateTime.UtcNow.AddHours(1);
            }
            wake.WaitOne(TimeSpan.FromMinutes(1));
        }
    }

    public void CheckDriverNow() { checkDriver = true; wake.Set(); }
    public void CheckAppNow() { checkApp = true; wake.Set(); }
    public void DustCleaned() { Dust.Cleaned(DateTime.Now); dust = Dust.Status(); }

    public void AddTo(Dictionary<string, object> s)
    {
        s["drives"] = drives; s["io"] = io; s["dust"] = dust; s["driver"] = driver; s["update"] = Updates.Status();
        s["alerts"] = Alerts.Out(); s["critical"] = Alerts.ActiveCritical();
    }
}
