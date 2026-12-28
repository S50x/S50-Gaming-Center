// S50 Gaming Center - entry point: tray icon, settings, floating overlay, hotkey, and the bridge to the UI.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

static class App
{
    public const string Name = "S50 Gaming Center";
    public const string Version = "0.0.18";
    // The program is app\S50.exe. "S50 Gaming Center.exe" above it starts it with a clean environment (launcher.c), so
    // everything that starts S50 again must go through Exe.
    public static readonly string Root = Path.GetDirectoryName(Path.GetDirectoryName(Application.ExecutablePath)) ?? "";
    public static readonly string Exe = Path.Combine(Root, "S50 Gaming Center.exe");
    public static bool IsSelf(string path) { return string.Equals(path, Exe, StringComparison.OrdinalIgnoreCase) || string.Equals(path, Application.ExecutablePath, StringComparison.OrdinalIgnoreCase); }
    public static string AppDir, ConfigPath, DataDir;
    public static Sensors Sensors;
    public static Dictionary<string, object> Config;
    public static Icon AppIcon;
    public static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 8 * 1024 * 1024 };

    [STAThread]
    static void Main(string[] args)
    {
        Safe.Harden();
        // "--quit": ask the running copy to close. Windows drops the message when a normal program sends it to an
        // elevated S50; the Setup is elevated too and uses the same message.
        if (Array.IndexOf(args, "--quit") >= 0) { AskToQuit(); return; }
        bool restart = Array.IndexOf(args, "--restart") >= 0;   // elevated relaunch: wait for the old copy to exit
        using (var mutex = new Mutex(false, "S50GamingCenter.Single"))
        {
            bool owned;
            try { owned = mutex.WaitOne(restart ? 60000 : 0); } catch (AbandonedMutexException) { owned = true; }
            if (!owned) { SignalOpen(); return; }

            // Not elevated but the admin launcher task exists: start through it (admin, no UAC prompt) and leave.
            if (!Log.IsAdmin && Array.IndexOf(args, "--no-elevate") < 0 && Tasks.Exists(Tasks.LaunchName))
            {
                mutex.ReleaseMutex();
                if (Tasks.Run(Tasks.LaunchName)) return;
                if (!mutex.WaitOne(0)) { SignalOpen(); return; }
            }
            try { Run(args); } finally { try { mutex.ReleaseMutex(); } catch { } }
        }
    }

    static void Run(string[] args)
    {
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            AppDir = Path.Combine(Root, "app");
            string cfgDir;
            try { cfgDir = Safe.Data; Safe.ImportOldData(); }
            catch (Exception e) { MessageBox.Show("S50 can not use its data folder safely. Delete it and start S50 again:\n" + e.Message, Name, MessageBoxButtons.OK, MessageBoxIcon.Error); return; }
            ConfigPath = Path.Combine(cfgDir, "config.json");
            DataDir = Safe.BrowserData;
            LoadConfig();
            try { AppIcon = new Icon(Path.Combine(AppDir, "s50.ico")); } catch { AppIcon = SystemIcons.Application; }

            Log.Write("start v" + Version + ", admin=" + Log.IsAdmin);
            if (Log.IsAdmin)
            {
                Tasks.Ensure();                              // so later normal launches start elevated without UAC
                if (StartupRunValue()) { Tasks.SetStartup(true); RemoveRunValue(); }   // migrate old HKCU Run entry
            }
            FanSettings.Current = FanSettings.From(Config["fans"] as Dictionary<string, object>);
            Sensors = new Sensors(Path.Combine(AppDir, "lib"));
            GameSettings.Current = GameSettings.From(Config["game"] as Dictionary<string, object>);
            AlertSettings.Current = AlertSettings.From(Config["alerts"] as Dictionary<string, object>);
            Gaming.SessionEnded = r => TrayHost.SessionReport(r);
            new Gaming(Path.Combine(AppDir, "presentmon", "PresentMon.exe"), cfgDir, () => { lock (Sensors.Lock) return Sensors.Snapshot; });
            new Monitor50(cfgDir, (k, v, critical) => TrayHost.Alert(k, v, critical));
            // whatever happens, undo gaming mode and give the fans back to the BIOS on the way out
            AppDomain.CurrentDomain.ProcessExit += (s, e) => StopAll();
            AppDomain.CurrentDomain.UnhandledException += (s, e) => { Log.Write("crash: " + e.ExceptionObject); StopAll(); };
            Application.ThreadException += (s, e) => Log.Write("ui error: " + e.Exception);
            Microsoft.Win32.SystemEvents.SessionEnding += (s, e) => StopAll();
            var host = new TrayHost(Array.IndexOf(args, "--tray") < 0);
            Application.Run(host);
            StopAll();
        }
    }

    static void StopAll()
    {
        try { if (Gaming.Current != null) Gaming.Current.Stop(); } catch (Exception e) { Log.Write("gaming stop: " + e.Message); }
        try { if (Monitor50.Current != null) Monitor50.Current.Stop(); } catch (Exception e) { Log.Write("monitor stop: " + e.Message); }
        Sensors.Stop();
    }

    // ------------------------------------------------------------------ relaunch elevated (one UAC prompt)
    public static void Elevate()
    {
        try
        {
            var psi = new System.Diagnostics.ProcessStartInfo(File.Exists(Exe) ? Exe : Application.ExecutablePath, "--restart") { UseShellExecute = true, Verb = "runas" };
            System.Diagnostics.Process.Start(psi);
            TrayHost.Current.Quit();
        }
        catch (Exception e) { Log.Write("elevate cancelled: " + e.Message); }
    }

    // a second launch asks the running one to open its window
    const string OpenMsgName = "S50GamingCenter.Open";
    [DllImport("user32.dll")] static extern uint RegisterWindowMessage(string s);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
    public static readonly uint OpenMsg = RegisterWindowMessage(OpenMsgName);
    public static readonly uint QuitMsg = RegisterWindowMessage("S50GamingCenter.Quit");
    // A copy that is still starting can not hear the message yet, so repeat it until that copy is gone (20 s at most).
    static void AskToQuit()
    {
        for (int i = 0; i < 40; i++)
        {
            PostMessage((IntPtr)0xffff, QuitMsg, IntPtr.Zero, IntPtr.Zero);
            try { Mutex m; if (!Mutex.TryOpenExisting("S50GamingCenter.Single", out m)) return; m.Dispose(); }
            catch (UnauthorizedAccessException) { return; }   // elevated copy, and this one is not: it never hears us
            Thread.Sleep(500);
        }
    }
    static void SignalOpen() { PostMessage((IntPtr)0xffff, OpenMsg, IntPtr.Zero, IntPtr.Zero); }

    // ------------------------------------------------------------------ config
    static readonly Dictionary<string, object> OverlayDefaults = new Dictionary<string, object> {
        { "off", false },      // turned off by the user: stays off, in games too, until the user turns it on
        { "enabled", false }, { "pos", "tc" }, { "opacity", 55 }, { "scale", 100 }, { "layout", "horizontal" },
        { "lock", false }, { "topmost", true }, { "snap", true }, { "x", null }, { "y", null },
        { "items", new ArrayList { "cpu.temp", "cpu.load", "gpu.temp", "gpu.load", "ram.used", "sys.time" } } };

    static void LoadConfig()
    {
        Config = null;
        try { if (File.Exists(ConfigPath)) Config = Json.Deserialize<Dictionary<string, object>>(File.ReadAllText(ConfigPath)); } catch { }
        if (Config == null) Config = new Dictionary<string, object>();
        if (!Config.ContainsKey("lang"))
            Config["lang"] = Thread.CurrentThread.CurrentUICulture.TwoLetterISOLanguageName == "ar" ? "ar" : "en";
        var o = Config.ContainsKey("overlay") ? Config["overlay"] as Dictionary<string, object> : null;
        if (o == null) o = new Dictionary<string, object>();
        foreach (var kv in OverlayDefaults) if (!o.ContainsKey(kv.Key)) o[kv.Key] = kv.Value;
        Config["overlay"] = o;
        if (!(Config.ContainsKey("fans") && Config["fans"] is Dictionary<string, object>)) Config["fans"] = new Dictionary<string, object>();
        if (!(Config.ContainsKey("alerts") && Config["alerts"] is Dictionary<string, object>)) Config["alerts"] = new Dictionary<string, object>();
        Config.Remove("rgb");   // lighting was removed in 0.4.0
        if (!(Config.ContainsKey("game") && Config["game"] is Dictionary<string, object>))
        {
            Config["game"] = new Dictionary<string, object>();
            // first run with FPS support: put the game values at the front of the overlay
            var items = new ArrayList { "game.fps", "game.low", "game.limit" };
            if (o["items"] is IEnumerable) foreach (var it in (IEnumerable)o["items"]) items.Add(it);
            o["items"] = items;
        }
    }

    public static void SaveConfig()
    {
        Js.Save(ConfigPath, Config);
    }

    // the first start of a new version says so
    public static void NoticeUpdated()
    {
        object old; Config.TryGetValue("version", out old);
        if ((old as string) == Version) return;
        Config["version"] = Version; SaveConfig();
        string from = old as string;
        if (from == null) return;                   // first run, or a version that did not note its number
        Log.Write("first start after the update from " + from);
        Popup.Add(Tr("تم تحديث S50", "S50 is updated"), Tr("صار عندك " + Version + " بدل " + from, "You now have " + Version + " instead of " + from), "settings", false);
    }

    public static string Lang { get { return (Config["lang"] as string) == "ar" ? "ar" : "en"; } }
    public static string Tr(string ar, string en) { return Lang == "ar" ? ar : en; }
    public static Dictionary<string, object> Overlay { get { return (Dictionary<string, object>)Config["overlay"]; } }

    // ------------------------------------------------------------------ start with Windows (scheduled task, elevated, no UAC)
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    static bool StartupRunValue()
    {
        using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey))
            return k != null && k.GetValue("S50GamingCenter") != null;
    }
    static void RemoveRunValue()
    {
        using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey, true))
            if (k != null) k.DeleteValue("S50GamingCenter", false);
    }
    public static bool Startup
    {
        get { return Tasks.Exists(Tasks.StartupName); }
        set { if (Log.IsAdmin) Tasks.SetStartup(value); }
    }
    public static Dictionary<string, object> State()
    {
        Dictionary<string, object> s;
        lock (Sensors.Lock) s = new Dictionary<string, object>(Sensors.Snapshot);
        if (Gaming.Current != null) s["game"] = Gaming.Current.Status();
        if (Monitor50.Current != null) Monitor50.Current.AddTo(s);
        return s;
    }

    public static Dictionary<string, object> ConfigForUi()
    {
        return new Dictionary<string, object> {
            { "lang", Lang }, { "overlay", Overlay }, { "startup", Startup }, { "version", Version },
            { "admin", Log.IsAdmin }, { "fans", Config["fans"] }, { "game", Config["game"] },
            { "alerts", Config["alerts"] }, { "price", Config.ContainsKey("price") ? Config["price"] : 0 } };
    }

    // ------------------------------------------------------------------ messages from the page
    public static void HandleMessage(string json, Action<object> reply)
    {
        var m = Json.Deserialize<Dictionary<string, object>>(json);
        string cmd = m.ContainsKey("cmd") ? m["cmd"] as string : "";
        switch (cmd)
        {
            case "hello":
                break;
            case "lang":
                Config["lang"] = (m["v"] as string) == "ar" ? "ar" : "en";
                SaveConfig();
                TrayHost.Current.RefreshMenu();
                break;
            case "overlay":
                var data = m["v"] as Dictionary<string, object>;
                if (data != null)
                    foreach (var kv in data)
                        if (OverlayDefaults.ContainsKey(kv.Key) && kv.Key != "x" && kv.Key != "y") Overlay[kv.Key] = kv.Value;
                if (data != null && data.ContainsKey("enabled")) Overlay["off"] = !Js.Bool(Overlay, "enabled", false);
                if (data != null && data.ContainsKey("pos")) { Overlay["x"] = null; Overlay["y"] = null; }
                SaveConfig();
                TrayHost.Current.RefreshMenu();
                TrayHost.Current.UpdateOverlay();
                break;
            case "startup":
                try { Startup = m["v"] is bool && (bool)m["v"]; } catch (Exception e) { Log.Write("startup: " + e.Message); }
                break;
            case "elevate":
                Elevate();
                return;
            case "pawnio":
                Safe.ShellOpen("https://pawnio.eu/");
                return;
            case "game":
                UpdateGame(m["v"] as Dictionary<string, object>);
                break;
            case "apps":
                reply(new Dictionary<string, object> { { "type", "apps" }, { "apps", Gaming.Closable() } });
                return;
            case "end":
                string prog = m["v"] as string;
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    bool ended = false;
                    try { ended = Gaming.End(prog); } catch (Exception e) { Log.Write("end: " + e.Message); }
                    TrayHost.OnUi(() => { try { reply(new Dictionary<string, object> { { "type", "ended" }, { "name", prog }, { "ok", ended } }); } catch { } });
                });
                return;
            case "sessions":
                Sessions(reply);
                return;
            case "session":
                reply(new Dictionary<string, object> { { "type", "session" }, { "session", Gaming.Current.Sessions.Get(m["v"] as string) } });
                return;
            case "sessionDel":
                Gaming.Current.Sessions.Delete(m["v"] as string);
                Sessions(reply);
                return;
            case "plan":
                PowerPlans.Set(m["v"] as string);
                Power(reply);
                return;
            case "power":
                Power(reply);
                return;
            case "price":
                Config["price"] = Math.Max(0, Math.Min(1000, Js.Num(m, "v") ?? 0));
                SaveConfig();
                break;
            case "games":
                reply(new Dictionary<string, object> { { "type", "games" }, { "games", GameSizes.Read() } });
                return;
            case "library":
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    try
                    {
                        var all = Library.Read();
                        TrayHost.OnUi(() => { try { reply(new Dictionary<string, object> { { "type", "library" }, { "games", all } }); } catch { } });
                        System.Threading.Tasks.Parallel.ForEach(all.Cast<Dictionary<string, object>>(), new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 4 }, g =>
                        {
                            string key = (string)g["key"], src = null; bool icon = false;
                            try { src = Library.Cover(key, out icon); } catch { }
                            if (src != null) TrayHost.OnUi(() => { try { reply(new Dictionary<string, object> { { "type", "cover" }, { "key", key }, { "src", src }, { "icon", icon } }); } catch { } });
                        });
                    }
                    catch (Exception e) { Log.Write("library: " + e.Message); }
                });
                return;
            case "play":
                string game = m["v"] as string; bool started = false;
                try { started = Library.Play(game); } catch (Exception e) { Log.Write("play: " + e.Message); }
                reply(new Dictionary<string, object> { { "type", "played" }, { "key", game }, { "ok", started } });
                return;
            case "leftovers":
            case "clean":
                var chosen = cmd == "clean" && m["v"] is System.Collections.IEnumerable && !(m["v"] is string) ? ((System.Collections.IEnumerable)m["v"]).OfType<string>().ToList() : null;
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    var r = new Dictionary<string, object> { { "type", "leftovers" }, { "items", new List<object>() } };
                    try { if (chosen != null) { r["asked"] = chosen.Count; r["done"] = Leftovers.Clean(chosen); } r["items"] = Leftovers.Find(); }
                    catch (Exception e) { r["failed"] = true; Log.Write("leftovers: " + e.Message); }
                    TrayHost.OnUi(() => { try { reply(r); } catch { } });
                });
                return;
            case "uninstall":
                var un = m["v"] as Dictionary<string, object>;
                string link = GameSizes.UninstallLink(Js.Str(un, "store"), Js.Str(un, "id"));
                if (link != null) { Log.Write("uninstall asked: " + link); Safe.ShellOpen(link); }
                return;
            case "cleanup":
                NvidiaDriver.OpenCleanup();
                return;
            case "cleaned":
                Monitor50.Current.DustCleaned();
                return;
            case "driverCheck":
                Monitor50.Current.CheckDriverNow();
                return;
            case "appCheck":
                Monitor50.Current.CheckAppNow();
                return;
            case "appInstall":
                InstallUpdate();
                return;
            case "appPage":
                Monitor50.Current.Updates.OpenPage();
                return;
            case "driverPage":
                NvidiaDriver.OpenPage(State()["driver"] as Dictionary<string, object>);
                return;
            case "alertsSeen":
                Monitor50.Current.Alerts.Clear();
                return;
            case "alerts":
                var av = m["v"] as Dictionary<string, object>;
                var ac = (Dictionary<string, object>)Config["alerts"];
                if (av != null)
                    foreach (var kv in av)
                        if (Array.IndexOf(new[] { "enabled", "sound", "report", "drives", "dust", "driver", "self", "cpu", "gpu" }, kv.Key) >= 0) ac[kv.Key] = kv.Value;
                SaveConfig();
                AlertSettings.Current = AlertSettings.From(ac);
                break;
            case "fans":
                UpdateFans(m["v"] as Dictionary<string, object>);
                break;
        }
        reply(new Dictionary<string, object> { { "type", "config" }, { "config", ConfigForUi() } });
    }
    static void InstallUpdate()
    {
        if (Gaming.Playing) return;                 // the page says so too: never restart in the middle of a game
        ThreadPool.QueueUserWorkItem(x =>
        {
            if (Monitor50.Current.Updates.Install()) TrayHost.Current.BeginInvoke(new Action(TrayHost.Current.Quit));
        });
    }
    static void Sessions(Action<object> reply)
    {
        reply(new Dictionary<string, object> { { "type", "sessions" }, { "sessions", Gaming.Current.Sessions.List() } });
    }
    static void Power(Action<object> reply)
    {
        var d = Monitor50.Current.Energy.Out();
        d["type"] = "power"; d["plans"] = PowerPlans.List();
        reply(d);
    }
    static void UpdateGame(Dictionary<string, object> v)
    {
        if (v == null) return;
        var g = (Dictionary<string, object>)Config["game"];
        foreach (var kv in v)
            if (Array.IndexOf(new[] { "enabled", "overlay", "power", "fans", "when", "close", "added", "ignored" }, kv.Key) >= 0) g[kv.Key] = kv.Value;
        SaveConfig();
        GameSettings.Current = GameSettings.From(g);
        if (v.ContainsKey("overlay") && GameSettings.Current.Overlay) { Overlay["off"] = false; SaveConfig(); }   // asked for it in games again
    }

    // {preset} | {channel, set:{mode, fixed, curve, source, kind}} | {silent:{idle, idleMin, night, from, to, dim}}
    static void UpdateFans(Dictionary<string, object> v)
    {
        if (v == null) return;
        var f = (Dictionary<string, object>)Config["fans"];
        object x;
        if (v.TryGetValue("preset", out x) && Array.IndexOf(new[] { "silent", "balanced", "performance", "full", "bios" }, x as string) >= 0)
            f["preset"] = x;
        if (v.TryGetValue("channel", out x) && x is string && v.ContainsKey("set") && v["set"] is Dictionary<string, object>)
        {
            var chans = f.ContainsKey("channels") ? f["channels"] as Dictionary<string, object> : null;
            if (chans == null) f["channels"] = chans = new Dictionary<string, object>();
            var c = chans.ContainsKey((string)x) ? chans[(string)x] as Dictionary<string, object> : null;
            if (c == null) chans[(string)x] = c = new Dictionary<string, object>();
            foreach (var kv in (Dictionary<string, object>)v["set"])
                if (kv.Key == "mode" || kv.Key == "fixed" || kv.Key == "curve" || kv.Key == "source" || kv.Key == "kind") c[kv.Key] = kv.Value;
        }
        if (v.TryGetValue("silent", out x) && x is Dictionary<string, object>)
        {
            var q = f.ContainsKey("silent") ? f["silent"] as Dictionary<string, object> : null;
            if (q == null) f["silent"] = q = new Dictionary<string, object>();
            foreach (var kv in (Dictionary<string, object>)x) q[kv.Key] = kv.Value;
        }
        SaveConfig();
        FanSettings.Current = FanSettings.From(f);
    }
}

// ====================================================================== tray + overlay host (hidden form)
class TrayHost : Form
{
    public static TrayHost Current;
    readonly NotifyIcon tray;
    readonly OverlayForm overlay;
    readonly System.Windows.Forms.Timer timer;
    readonly bool openAtStart;

    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] static extern bool ChangeWindowMessageFilterEx(IntPtr h, uint msg, uint action, IntPtr p);

    public TrayHost(bool open)
    {
        Current = this;
        openAtStart = open;
        ShowInTaskbar = false;
        FormBorderStyle = FormBorderStyle.None;
        Opacity = 0;
        Size = new Size(1, 1);

        tray = new NotifyIcon { Icon = App.AppIcon, Text = App.Name, Visible = true };
        tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) OpenWindow(); };
        RefreshMenu();

        overlay = new OverlayForm((x, y) =>
        {
            App.Overlay["x"] = x; App.Overlay["y"] = y; App.Overlay["pos"] = "custom";
            App.SaveConfig();
        });

        timer = new System.Windows.Forms.Timer { Interval = 1000 };
        timer.Tick += (s, e) =>
        {
            UpdateOverlay(); MainWindow.Push(); UpdateTrayText(); Popup.Next();
        };
        timer.Start();
    }

    protected override void SetVisibleCore(bool value)
    {
        if (!IsHandleCreated)
        {
            CreateHandle();
            RegisterHotKey(Handle, 1, 0x2 | 0x4 | 0x4000, (uint)Keys.O);   // Ctrl+Shift+O, no repeat
            signals = new Signals(this);
            if (openAtStart) BeginInvoke(new Action(OpenWindow));
            BeginInvoke(new Action(App.NoticeUpdated));
        }
        base.SetVisibleCore(false);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0312 && m.WParam.ToInt32() == 1) ToggleOverlay();   // WM_HOTKEY
        base.WndProc(ref m);
    }

    // Windows sends broadcasts only to hidden windows without an owner, and this form has one. A normal program may ask
    // an elevated S50 to show its window; closing it is only accepted from an equal or higher one, like the Setup.
    Signals signals;
    class Signals : NativeWindow
    {
        readonly TrayHost host;
        public Signals(TrayHost h) { host = h; CreateHandle(new CreateParams { Caption = "S50 signals" }); ChangeWindowMessageFilterEx(Handle, App.OpenMsg, 1, IntPtr.Zero); }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == App.OpenMsg) host.OpenWindow();
            else if (m.Msg == App.QuitMsg) host.Quit();
            base.WndProc(ref m);
        }
    }

    void OpenWindow() { MainWindow.ShowOrActivate(null); }

    // ---- notifications (called from other threads)
    public static void OnUi(Action a) { try { var t = Current; if (t != null && t.IsHandleCreated) t.BeginInvoke(a); } catch { } }

    public static void Alert(string key, string value, bool critical)
    {
        OnUi(() =>
        {
            string k = key.Split(':')[0];
            Popup.Add(Alerts.Title(key), Alerts.Body(key, value), k == "driver" || k == "app" ? "settings" : k.StartsWith("drive") ? "storage" : "fans", critical);
            if (critical && AlertSettings.Current.Sound) System.Media.SystemSounds.Exclamation.Play();
            Current.UpdateOverlay();
        });
    }

    public static void SessionReport(Dictionary<string, object> r)
    {
        if (!AlertSettings.Current.Report) return;
        string t = App.Tr("مدة اللعب ", "Played ") + (int)Math.Round((Js.Num(r, "secs") ?? 0) / 60) + App.Tr(" دقيقة", " min");
        if (Js.Num(r, "fps").HasValue) t += "\n" + Js.Num(r, "fps") + " FPS";
        double? g = Js.Num(Js.Obj(r, "gpuT"), "max"), c = Js.Num(Js.Obj(r, "cpuT"), "max");
        if (g.HasValue) t += "\n" + App.Tr("أعلى حرارة: ", "Hottest: ") + "GPU " + g + "°" + (c.HasValue ? "  CPU " + c + "°" : "");
        OnUi(() => Popup.Add(Js.Str(r, "name"), t, "sessions", false));
    }

    void ToggleOverlay()
    {
        OverlayData.Toggle(App.Overlay);
        App.SaveConfig();
        RefreshMenu();
        UpdateOverlay();
        MainWindow.PushConfig();
    }

    public void RefreshMenu()
    {
        var menu = new ContextMenuStrip { RightToLeft = App.Lang == "ar" ? RightToLeft.Yes : RightToLeft.No };
        menu.Items.Add(App.Tr("فتح البرنامج", "Open"), null, (s, e) => OpenWindow());
        var ov = new ToolStripMenuItem(App.Tr("الشاشة العائمة", "Overlay") + "   Ctrl+Shift+O", null, (s, e) => ToggleOverlay());
        ov.Checked = Js.Bool(App.Overlay, "enabled", false) && !Js.Bool(App.Overlay, "off", false);
        menu.Items.Add(ov);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(App.Tr("إيقاف البرنامج", "Quit"), null, (s, e) => Quit());
        var old = tray.ContextMenuStrip;
        tray.ContextMenuStrip = menu;
        if (old != null) old.Dispose();
    }

    void UpdateTrayText()
    {
        var s = App.State();
        var c = s.ContainsKey("cpu") ? s["cpu"] as Dictionary<string, object> : null;
        var g = s.ContainsKey("gpu") ? s["gpu"] as Dictionary<string, object> : null;
        string t = App.Name;
        if (c != null && c.ContainsKey("temp")) t += "\nCPU " + c["temp"] + "°C";
        if (g != null && g.ContainsKey("temp")) t += "\nGPU " + g["temp"] + "°C";
        tray.Text = t.Length > 63 ? t.Substring(0, 63) : t;
    }

    public void UpdateOverlay()
    {
        try { overlay.Apply(OverlayData.Build(App.State(), App.Overlay)); } catch { }
    }

    public void Quit()
    {
        timer.Stop();
        tray.Visible = false;
        MainWindow.CloseIfOpen();
        Application.Exit();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        UnregisterHotKey(Handle, 1);
        if (signals != null) signals.DestroyHandle();
        tray.Visible = false;
        base.OnFormClosed(e);
    }
}

// ====================================================================== overlay tiles
static class OverlayData
{
    static bool on, byGame;               // turned on now (it may still wait for its limit), and is that by gaming mode
    static DateTime since = DateTime.MaxValue, until = DateTime.MinValue;

    // due: the limit the user chose is there, or something is too hot
    public static bool Decide(Dictionary<string, object> o, bool gameInFront, bool showInGames, bool due)
    {
        byGame = gameInFront && showInGames;
        on = !Js.Bool(o, "off", false) && (byGame || Js.Bool(o, "enabled", false));
        return on && (!byGame || due);
    }

    // The limit can change every second: it must last 3 seconds to show the overlay, which then stays 10 seconds after it.
    public static bool Due(string when, string limit, DateTime now)
    {
        if (when == "always") { since = DateTime.MaxValue; until = DateTime.MinValue; return true; }
        if (!string.IsNullOrEmpty(limit) && (when == limit || (when == "hw" && limit != "cap")))
        {
            if (since == DateTime.MaxValue) since = now;
            if ((now - since).TotalSeconds >= 3) until = now.AddSeconds(10);
        }
        else since = DateTime.MaxValue;
        return now < until;
    }

    // Ctrl+Shift+O and the tray menu
    public static void Toggle(Dictionary<string, object> o)
    {
        o["off"] = on;
        if (!on && !byGame) o["enabled"] = true;
    }

    static string TempCol(double t) { return t >= 85 ? "#ff4d55" : t >= 70 ? "#ffb020" : "#5fd38d"; }
    static string LoadCol(double v) { return v >= 90 ? "#ff4d55" : v >= 70 ? "#ffb020" : null; }

    public static Dictionary<string, object> Build(Dictionary<string, object> s, Dictionary<string, object> o)
    {
        var tiles = new ArrayList();
        var items = o["items"] as IEnumerable ?? new ArrayList();   // ArrayList or object[] depending on origin
        var cpu = s.ContainsKey("cpu") ? (Dictionary<string, object>)s["cpu"] : new Dictionary<string, object>();
        var gpu = s.ContainsKey("gpu") ? (Dictionary<string, object>)s["gpu"] : new Dictionary<string, object>();
        var ram = s.ContainsKey("ram") ? (Dictionary<string, object>)s["ram"] : new Dictionary<string, object>();
        var net = s.ContainsKey("net") ? (Dictionary<string, object>)s["net"] : new Dictionary<string, object>();
        var game = s.ContainsKey("game") ? (Dictionary<string, object>)s["game"] : new Dictionary<string, object>();
        bool playing = game.ContainsKey("playing") && (bool)game["playing"];
        var crit = s.ContainsKey("critical") ? s["critical"] as List<object> : null;
        if (crit != null)
            foreach (string k in crit)
                Tile(tiles, "!", "", k == "cpuHot" ? App.Tr("المعالج حار", "CPU hot") : k == "gpuHot" ? App.Tr("الكرت حار", "GPU hot") : App.Tr("مروحة وقفت", "Fan stopped"), "#ff4d55");
        foreach (var it in items)
        {
            string k = it as string;
            switch (k)
            {
                case "cpu.temp": Add(tiles, cpu, "temp", "°", App.Tr("حرارة CPU", "CPU Temp"), true, false); break;
                case "cpu.load": Add(tiles, cpu, "load", "%", App.Tr("ضغط CPU", "CPU Load"), false, true); break;
                case "cpu.clock": Add(tiles, cpu, "clock", "MHz", App.Tr("تردد CPU", "CPU Clock"), false, false); break;
                case "cpu.power": Add(tiles, cpu, "power", "W", App.Tr("واط CPU", "CPU Power"), false, false); break;
                case "gpu.temp": Add(tiles, gpu, "temp", "°", App.Tr("حرارة GPU", "GPU Temp"), true, false); break;
                case "gpu.load": Add(tiles, gpu, "load", "%", App.Tr("ضغط GPU", "GPU Load"), false, true); break;
                case "gpu.clock": Add(tiles, gpu, "clock", "MHz", App.Tr("تردد GPU", "GPU Clock"), false, false); break;
                case "gpu.power": Add(tiles, gpu, "power", "W", App.Tr("واط GPU", "GPU Power"), false, false); break;
                case "gpu.vram": Add(tiles, gpu, "vramUsed", "GB", "VRAM", false, false); break;
                case "ram.used": Add(tiles, ram, "used", "GB", App.Tr("الرام", "RAM"), false, false); break;
                case "ram.load": Add(tiles, ram, "load", "%", App.Tr("ضغط الرام", "RAM Load"), false, true); break;
                case "net.ping":
                    if (net.ContainsKey("ping") && Convert.ToInt32(net["ping"]) >= 0) Tile(tiles, net["ping"].ToString(), "ms", App.Tr("البنق", "Ping"), null);
                    break;
                case "game.fps": Add(tiles, game, "fps", "", "FPS", false, false); break;
                case "game.low": Add(tiles, game, "low", "", App.Tr("أقل 1%", "1% Low"), false, false); break;
                case "game.ms": Add(tiles, game, "ms", "ms", App.Tr("زمن الفريم", "Frame"), false, false); break;
                case "game.limit":
                    string lim = game.ContainsKey("limit") ? game["limit"] as string : "";
                    if (!string.IsNullOrEmpty(lim))
                        Tile(tiles, lim == "gpu" ? "GPU" : lim == "cpu" ? "CPU" : "CAP", "", App.Tr("محدود بـ", "Limited by"), lim == "gpu" ? "#76b900" : lim == "cpu" ? "#ff7a45" : "#9fc6ff");
                    break;
                case "sys.time": Tile(tiles, DateTime.Now.ToString("HH:mm"), "", App.Tr("الساعة", "Time"), null); break;
            }
        }
        var d = new Dictionary<string, object>(o);
        d["tiles"] = tiles;
        bool front = playing && game.ContainsKey("focused") && (bool)game["focused"];
        bool due = Due(GameSettings.Current.When, front ? Js.Str(game, "limit") : null, DateTime.UtcNow) || (crit != null && crit.Count > 0);
        d["enabled"] = Decide(o, front, GameSettings.Current.Overlay, due);
        if (front) d["lock"] = true;      // never catch a click meant for the game
        d["theme"] = "dark";
        d["label_color"] = "#9aa1ad";
        return d;
    }

    static void Add(ArrayList tiles, Dictionary<string, object> src, string key, string unit, string label, bool temp, bool load)
    {
        if (!src.ContainsKey(key) || src[key] == null) return;
        double v = Convert.ToDouble(src[key]);
        string col = temp ? TempCol(v) : load ? LoadCol(v) : null;
        string txt = v % 1 == 0 ? v.ToString("0") : v.ToString("0.0");
        Tile(tiles, txt, unit, label, col);
    }

    static void Tile(ArrayList tiles, string v, string u, string l, string c)
    {
        tiles.Add(new Dictionary<string, object> { { "v", v }, { "u", u }, { "l", l }, { "c", c ?? "#ffffff" } });
    }
}
