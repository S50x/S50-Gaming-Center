// Security tests, run by source\test.ps1 here and on GitHub before every release. args[0] = an empty folder to work in.
using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Net; using System.Security.Cryptography; using System.Text; using System.Threading;

static class Tests
{
    static int ok, bad;
    static void T(string name, bool pass) { if (pass) ok++; else bad++; Console.WriteLine((pass ? "PASS " : "FAIL ") + name); }

    static string release, ran; static bool locked;
    static readonly byte[] file = Encoding.ASCII.GetBytes("pretend setup");
    class C { public int def; public float last; public void SetSoftware(float v) { last = v; } public void SetDefault() { def++; } }

    class Usb : MemoryStream
    {
        public List<string> Sent = new List<string>(); public bool Broken;
        public override void Write(byte[] b, int o, int n) { if (Broken) throw new IOException("gone"); Sent.Add(BitConverter.ToString(b, o, n)); }
    }

    static int Main(string[] a)
    {
        App.Config = new Dictionary<string, object> { { "lang", "en" } };
        Environment.SetEnvironmentVariable("WEBVIEW2_BROWSER_EXECUTABLE_FOLDER", "C:\\x"); Environment.SetEnvironmentVariable("COR_PROFILER_PATH", "C:\\x.dll");
        Safe.Harden();
        T("hostile environment is cleared", Environment.GetEnvironmentVariable("WEBVIEW2_BROWSER_EXECUTABLE_FOLDER") == null && Environment.GetEnvironmentVariable("COR_PROFILER_PATH") == null);
        T("only S50's page gives commands", MainWindow.Ours("https://s50.invalid/index.html") && !new[] { "https://s50.app/", "http://s50.invalid/", "https://s50.invalid.x.com/", "https://s50.invalid@x.com/", "https://s50.invalid:444/", "file:///c:/x", null }.Any(MainWindow.Ours));
        T("Program Files check", Safe.InProgramFiles(@"C:\Program Files\S50 Gaming Center\x.exe") && !new[] { @"E:\x.exe", @"C:\Program Files Evil\x.exe", @"C:\Program Files\..\Users\x.exe" }.Any(Safe.InProgramFiles));
        T("protected programs are never closed", Gaming.MayClose(@"C:\Apps\Discord\Discord.exe") && !new[] { @"C:\Windows\System32\lsass.exe", @"D:\bdagent.exe", "C:\\a\" b.exe", @"C:\x.bat", "C:\\a|b.exe", "", App.Exe }.Any(Gaming.MayClose));

        var s = FanSettings.From(App.Json.Deserialize<Dictionary<string, object>>("{\"silent\":{\"idleMin\":\"abc\"},\"channels\":{\"c1\":{\"mode\":\"curve\",\"curve\":[[\"x\",{}],[40,\"y\"]]},\"c2\":{\"mode\":\"fixed\",\"fixed\":\"zzz\"},\"c3\":{\"mode\":\"fixed\",\"fixed\":0}}}"));
        var cs = new[] { new C(), new C(), new C() }; var hw = new HwReading { CpuTemp = 95 };
        for (int i = 0; i < 3; i++) hw.Channels.Add(new FanChannel { Id = "c" + (i + 1), Name = "f", Kind = i == 2 ? "pump" : "cpu", Control = cs[i], Rpm = 1000, Pct = 40 });
        var fans = new FanEngine(); fans.Tick(hw, 40, "balanced", false, s);
        T("too hot: all fans 100 % even with damaged settings", cs.All(c => c.last == 100));
        hw.CpuTemp = 50; for (int i = 0; i < 60; i++) fans.Tick(hw, 40, "balanced", false, s);
        T("the pump keeps its minimum", cs[2].last >= 50);

        var ck = new HwReading(); foreach (var n in new[] { "Core #7=3988", "Core #1=5225", "Core #1 (Effective)=5400", "Cores (Average)=5300", "Bus Speed=9000", "Core #2=NaN", "Core #8=3458" }) ck.AddClock(n.Split('=')[0], double.Parse(n.Split('=')[1], System.Globalization.CultureInfo.InvariantCulture));
        T("the CPU clock is the fastest core's", ck.CpuClock == 5225);

        // ---- Intel CPUs: the names LibreHardwareMonitor gives them
        Func<string, double?> temp = list => { var r = new HwReading(); foreach (var n in list.Split(';')) r.AddCpuTemp(n.Split('=')[0].TrimStart('*'), double.Parse(n.Split('=')[1]), n[0] == '*'); return r.CpuTemp; };
        T("Intel: the package temperature", temp("Core Max=71;Core Average=60;CPU Core #1=71;CPU Core #1 Distance to TjMax=29;CPU Package=72;*CPU=50") == 72);
        T("old Intel: the hottest core", temp("CPU Core #1=48;CPU Core #2=55;CPU Core #3=51;CPU Core #2 Distance to TjMax=95") == 55 && temp("CPU Core=44") == 44);
        T("a CPU the library does not know: the board's sensor", temp("*System=35;*CPU=52;*Temperature #1=90") == 52 && temp("*System=35") == null);
        T("AMD: still Tctl/Tdie", temp("CCD1 (Tdie)=80;Core (Tctl)=70;Core (Tctl/Tdie)=65;*CPU=50") == 65);
        var ic = new HwReading(); foreach (var n in new[] { "Bus Speed=9000", "CPU Core #1=4771", "P-Core #2=5700", "E-Core #9=4400", "CPU Core #1 (Effective)=9000" }) ic.AddClock(n.Split('=')[0], double.Parse(n.Split('=')[1]));
        T("Intel: the clock is the fastest core's", ic.CpuClock == 5700);

        // ---- NZXT hubs, with a pretend device
        var usb = new Usb(); var hub = new NzxtHub(0x2006, "/nzxt/2006/0", usb); var none = new HwReading(); hub.Read(none, false);
        T("NZXT: the hub is started, nothing shown before it answers", none.Channels.Count == 0 && usb.Sent.SequenceEqual(new[] { "60-02-01-E8-03-01-E8-03", "60-03" }));
        var rep = new byte[64]; rep[0] = 0x67; rep[1] = 2; rep[16] = 2; rep[17] = 1; rep[24] = 0x4C; rep[25] = 4; rep[26] = 0x20; rep[27] = 3; rep[40] = 40; rep[41] = 35;
        hub.Report(new byte[64], 64); hub.Report(rep, 20); hub.Report(rep, 64);
        var nz = new HwReading { CpuTemp = 95 }; hub.Read(nz, false);
        T("NZXT: speeds are read", nz.Channels.Count == 3 && nz.Channels[0].Rpm == 1100 && nz.Channels[1].Rpm == 800 && nz.Channels[0].Pct == 40);
        usb.Sent.Clear(); var eng = new FanEngine(); eng.Tick(nz, 40, "balanced", false, new FanSettings());
        T("NZXT: too hot, connected fans at 100 %", usb.Sent.SequenceEqual(new[] { "62-01-01-64-00-00", "62-01-02-00-64-00" }));
        usb.Sent.Clear(); eng.ReleaseAll();
        T("NZXT: a safe speed is left behind", usb.Sent.OrderBy(q => q).SequenceEqual(new[] { "62-01-01-3C-00-00", "62-01-02-00-3C-00" }));
        eng.Tick(nz, 40, "balanced", false, new FanSettings()); usb.Sent.Clear();
        nz = new HwReading { CpuTemp = 95 }; hub.Read(nz, true); eng.Tick(nz, 40, "full", false, new FanSettings()); eng.ReleaseAll();
        T("NZXT: nothing is written while CAM is open", nz.Channels.Count == 3 && nz.Channels[0].Rpm == 1100 && usb.Sent.Count == 0);
        nz = new HwReading { CpuTemp = 50 }; hub.Read(nz, false); eng.Tick(nz, 40, "full", false, new FanSettings()); usb.Sent.Clear();
        for (int i = 0; i < 3; i++) hub.Read(new HwReading(), false);
        T("NZXT: a forgotten speed is sent again", usb.Sent.Count == 2);
        var grid = new NzxtHub(0x1711, "/nzxt/1711/0", usb); var g1 = new byte[21]; g1[0] = 4; g1[3] = 3; g1[4] = 0x84; g1[15] = 0x52; grid.Report(g1, 21); g1[15] = 0xF2; grid.Report(g1, 21);
        nz = new HwReading(); grid.Read(nz, true);
        T("NZXT Grid+: fan 6 is read, a wrong number is ignored", nz.Channels.Count == 1 && nz.Channels[0].Id == "/nzxt/1711/0/fan/5" && nz.Channels[0].Rpm == 900 && BitConverter.ToString(NzxtHub.SpeedMessage(true, false, 5, 70)) == "02-4D-05-00-46");
        T("NZXT Control Hub: the fifth fan", NzxtHub.Fans(0x2022) == 5 && BitConverter.ToString(NzxtHub.SpeedMessage(false, true, 4, 70)) == "62-01-10-00-00-00-00-46");
        usb.Broken = true; try { hub.Set(0, 50); } catch (IOException) { }
        T("NZXT: an unplugged hub is noticed", hub.Dead);
        var kr = new C(); var ke = new FanEngine(); var khw = new HwReading { CpuTemp = 50 }; khw.Channels.Add(new FanChannel { Id = "k", Name = "pump", Kind = "pump", Control = kr, Rpm = 2000, Pct = 60, Safe = 80 });
        ke.Tick(khw, 40, "balanced", false, new FanSettings()); ke.ReleaseAll();
        T("Kraken: the pump is left at a safe speed", kr.last == 80 && kr.def == 0);

        // ---- a pump and fans together on a case fan header
        Func<string, string, string, double, C> role = (found, kind, preset, cpu) =>
        {
            var c = new C(); var e = new FanEngine(); var set = FanSettings.From(App.Json.Deserialize<Dictionary<string, object>>("{\"channels\":{\"x\":{\"kind\":\"" + kind + "\"}}}"));
            for (int i = 0; i < 60; i++) { var h = new HwReading { CpuTemp = cpu }; h.Channels.Add(new FanChannel { Id = "x", Name = "System Fan #2", Kind = found, Control = c, Rpm = 1500, Pct = 60 }); e.Tick(h, 35, preset, false, set); }
            return c;
        };
        T("water cooling on a case header: never under 60 %", role("sys", "aio", "silent", 35).last == 60 && role("sys", "auto", "silent", 35).last == 20);
        T("water cooling on a case header: faster as the CPU heats up", role("sys", "aio", "balanced", 80).last == 85 && role("sys", "aio", "balanced", 95).last == 100);
        T("a recognised pump can not be turned into a case fan", role("pump", "sys", "silent", 35).last == 70 && role("sys", "nonsense", "silent", 35).last == 20);

        // ---- the overlay stays off once it is turned off
        var o1 = new Dictionary<string, object> { { "enabled", false }, { "off", false } };
        bool before = OverlayData.Decide(o1, true, true, true); OverlayData.Toggle(o1);
        T("overlay: off in a game stays off, also in the next one", before && !OverlayData.Decide(o1, true, true, true) && !OverlayData.Decide(o1, false, true, true) && !OverlayData.Decide(o1, true, true, true));
        OverlayData.Toggle(o1); T("overlay: on again in the game, and still not on the desktop", OverlayData.Decide(o1, true, true, true) && !OverlayData.Decide(o1, false, true, true));
        OverlayData.Toggle(o1); T("overlay: on from the desktop", OverlayData.Decide(o1, false, true, true)); OverlayData.Toggle(o1);
        T("overlay: off on the desktop is off in games", !OverlayData.Decide(o1, false, true, true) && !OverlayData.Decide(o1, true, true, true));

        // ---- the overlay only while the CPU is the limit
        var t0 = new DateTime(2026, 1, 1); Func<string, string, int, bool> due = (w, lim, sec) => OverlayData.Due(w, lim, t0.AddSeconds(sec));
        T("bottleneck: a short CPU limit shows nothing", !due("cpu", "gpu", 0) && !due("cpu", "cpu", 1) && !due("cpu", "cpu", 2) && !due("cpu", "gpu", 3) && !due("cpu", "cpu", 4) && !due("cpu", "cpu", 6));
        T("bottleneck: a lasting one does, until 10 seconds after it", due("cpu", "cpu", 7) && due("cpu", "gpu", 12) && !due("cpu", "", 18));
        due("hw", "gpu", 30); T("bottleneck: either of them, but not an FPS limit", due("hw", "cpu", 33) && !due("hw", "cap", 44) && !due("hw", "cap", 49));
        var ob = new Dictionary<string, object> { { "enabled", true }, { "off", false } };
        T("bottleneck: hidden while waiting, and one press still turns it off", !OverlayData.Decide(ob, true, true, false) && OverlayData.Decide(ob, false, true, false));
        OverlayData.Decide(ob, true, true, false); OverlayData.Toggle(ob); T("bottleneck: off means off", !OverlayData.Decide(ob, true, true, true));
        Func<string, string> when = w => GameSettings.From(new Dictionary<string, object> { { "when", w } }).When;
        T("bottleneck: a damaged setting means always", when("cpu") == "cpu" && when("x") == "always" && due("always", null, 60));

        // ---- uninstall only opens the store or Windows
        T("uninstall: the right page for each store", GameSizes.UninstallLink("Steam", "730") == "steam://uninstall/730" && GameSizes.UninstallLink("Epic", "").StartsWith("com.epicgames.launcher:") && GameSizes.UninstallLink("Windows", null) == "ms-settings:appsfeatures");
        T("uninstall: nothing else gets through", new[] { "", null, "730/../x", "730\n", "calc.exe", "12345678901" }.All(x => GameSizes.UninstallLink("Steam", x) == null) && GameSizes.UninstallLink("x", "730") == null && GameSizes.UninstallLink(null, null) == null);

        // ---- my games
        T("library: Epic link, also the short one, nothing gets out of its place", Library.EpicLink("fn", "4fe7", "Fortnite", "launch") == "com.epicgames.launcher://apps/fn%3A4fe7%3AFortnite?action=launch&silent=true"
            && Library.EpicLink(null, "", "Sugar", "launch") == "com.epicgames.launcher://apps/Sugar?action=launch&silent=true" && Library.EpicLink("a", "b", "c?x=1&\"/..", "launch").Substring(29).Count(c => c == '?' || c == '"' || c == '/') == 2 && Library.EpicLink("a", "b", "", "launch") == null);
        Func<string, string, string, string, Dictionary<string, object>> epic = (nm, ap, mn, dr) => new Dictionary<string, object> { { "DisplayName", nm }, { "AppName", ap }, { "MainGameAppName", mn }, { "InstallLocation", dr }, { "CatalogNamespace", "n" }, { "CatalogItemId", "i" } };
        var el = new List<Dictionary<string, object>>();
        GameSizes.EpicInstalled(el, new List<Dictionary<string, object>> { null, epic("Game", "G", "G", "D:/E/Game"), epic("Skin", "S", "G", "D:/E/Game"), epic("Edition", "E2", "Other", "D:/E/Ed"), epic("Gone", "X", "", "D:/gone"), epic(null, "N", "", @"D:\E\No Name\") },
            new List<Dictionary<string, object>> { epic(null, "G", null, "D:/E/Game"), epic(null, "UE_5.3", null, "D:/E/UE"), epic(null, "M", null, @"D:\E\Missed") }, p => p != "D:/gone");
        T("library: every installed Epic game, from both of its lists", string.Join(",", el.Where(g => g["run"] != null).Select(g => (string)g["name"])) == "Game,Edition,No Name,Missed");
        string cat = "[{\"id\":\"i\",\"namespace\":\"n\",\"title\":\"Owned\",\"categories\":[{\"path\":\"games\"}],\"releaseInfo\":[{\"appId\":\"Own\"}]},{\"id\":\"i2\",\"namespace\":\"n\",\"title\":\"Game\",\"categories\":[{\"path\":\"games\"}],\"releaseInfo\":[{\"appId\":\"G\"}]},{\"id\":\"i3\",\"title\":\"Addon\",\"mainGameItem\":{\"id\":\"i\"},\"categories\":[{\"path\":\"games\"}],\"releaseInfo\":[{\"appId\":\"D\"}]},{\"id\":\"i4\",\"title\":\"Engine\",\"categories\":[{\"path\":\"engines\"}],\"releaseInfo\":[{\"appId\":\"UE\"}]}]";
        var own = Library.Build(el, new List<string>(), GameSizes.EpicCatalog(Convert.ToBase64String(Encoding.UTF8.GetBytes(cat))), p => p, p => false).Cast<Dictionary<string, object>>().ToList();
        T("library: owned Epic games that are not installed come last, once", string.Join(",", own.Select(g => g["name"] + ((bool)g["here"] ? "" : "*"))) == "Edition,Game,Missed,No Name,Owned*" && Library.Target((string)own[4]["key"]) == "com.epicgames.launcher://apps/n%3Ai%3AOwn?action=install");
        T("library: Steam link", Library.SteamLink("730") == "steam://rungameid/730" && Library.SteamLink("73 0") == null && Library.SteamLink(null) == null);
        Func<string, string, string, string, string, long, Dictionary<string, object>> got = (n, st, id, dr, rn, pl) => new Dictionary<string, object> { { "name", n }, { "store", st }, { "id", id }, { "dir", dr }, { "run", rn }, { "played", pl } };
        var lib = Library.Build(new List<Dictionary<string, object>> { got("Old", "Steam", "1", @"C:\S\steamapps\common\Old", "steam://rungameid/1", 5), got("CS", "Steam", "730", @"C:\S\steamapps\common\CS", "steam://rungameid/730", 9), got("Proton 9.0", "Steam", "2", @"C:\S\steamapps\common\P", "steam://rungameid/2", 0), got("Dlc", "Epic", "", @"D:\E\F", null, 0) },
            new List<string> { @"c:\s\steamapps\common\cs\cs2.exe", @"D:\G\a.exe", @"D:\G\b.exe", @"C:\Riot Games\VALORANT\live\v.exe" }, new List<Dictionary<string, object>>(), p => p.StartsWith(@"D:\G") ? "Mine" : "VALORANT", p => p.EndsWith("RiotClientServices.exe")).Cast<Dictionary<string, object>>().ToList();
        T("library: last played first, each game once, no tools or add-ons", string.Join(",", lib.Select(g => (string)g["name"])) == "CS,Old,Mine,VALORANT");
        T("library: starts only what it listed", Library.Target("steam:730") == "steam://rungameid/730" && Library.Target((string)lib[3]["key"]) == @"C:\Riot Games\Riot Client\RiotClientServices.exe" && Library.Target("calc.exe") == null && Library.Target(null) == null && !Library.Play(@"exe:c:\windows\system32\calc.exe"));
        T("library: Xbox games start through their helper", Library.Starter(@"D:\XboxGames\Halo\Content\bin\halo.exe", p => true) == @"D:\XboxGames\Halo\Content\gamelaunchhelper.exe" && Library.Starter(@"D:\XboxGames\Halo\Content\bin\halo.exe", p => false).EndsWith("halo.exe"));

        // ---- Xbox games
        const string ms = "CN=Microsoft Corporation, O=Microsoft Corporation, L=Redmond, S=Washington, C=US";
        T("xbox: names the way Windows makes them", Xbox.PublisherId(ms) == "8wekyb3d8bbwe" && Xbox.Family("Microsoft.Halo_1.2.3.0_x64__8wekyb3d8bbwe") == "Microsoft.Halo_8wekyb3d8bbwe" && Xbox.Family("odd") == null && Xbox.Family(null) == null);
        T("xbox: the drive's mark", Xbox.GamingRoot(Encoding.ASCII.GetBytes("RGBX").Concat(new byte[] { 1, 0, 0, 0 }).Concat(Encoding.Unicode.GetBytes("My Games\0")).ToArray()) == "My Games"
            && Xbox.GamingRoot(Encoding.ASCII.GetBytes("RGBX").Concat(new byte[] { 1, 0, 0, 0 }).Concat(Encoding.Unicode.GetBytes("..\\x\0")).ToArray()) == null && Xbox.GamingRoot(new byte[3]) == null);
        T("xbox: a link starts an app and nothing else", Xbox.Link("Microsoft.Halo_8wekyb3d8bbwe", "Game") == @"shell:AppsFolder\Microsoft.Halo_8wekyb3d8bbwe!Game" && Xbox.Link("..\\calc.exe", "Game") == null && Xbox.Link("Microsoft.Halo_8wekyb3d8bbwe", "a\" b") == null && Xbox.Link(null, null) == null);
        string xb = Path.Combine(a[0], "xb"); foreach (var d in new[] { "halo/pic", "addon", "uwp", "none", "tool" }) Directory.CreateDirectory(Path.Combine(xb, d));
        Action<string, string> put = (f, t) => File.WriteAllText(Path.Combine(xb, f), t);
        put("halo/MicrosoftGame.config", "<Game configVersion=\"1\"><Identity Name=\"Microsoft.Halo\" Publisher=\"" + ms + "\"/><ExecutableList><Executable Name=\"bin\\halo.exe\" Id=\"HaloApp\"/></ExecutableList><ShellVisuals DefaultDisplayName=\"Halo\" Square150x150Logo=\"pic\\Logo.png\"/></Game>");
        put("halo/pic/Logo.scale-200.png", "123"); put("halo/pic/Logo.scale-100.png", "1");
        put("addon/MicrosoftGame.config", "<Game><Identity Name=\"Microsoft.HaloMaps\" Publisher=\"" + ms + "\"/></Game>");
        put("uwp/xboxservices.config", "{}"); put("uwp/AppxManifest.xml", "<Package xmlns=\"http://x\"><Identity Name=\"Pub.Racer\" Publisher=\"" + ms + "\"/><Applications><Application Id=\"App\" Executable=\"racer.exe\"/></Applications></Package>");
        put("tool/MicrosoftGame.config", "<Game><Identity Name=\"Microsoft.GamingApp\" Publisher=\"" + ms + "\"/><ExecutableList><Executable Name=\"a.exe\"/></ExecutableList></Game>");
        var hx = Xbox.Game(Path.Combine(xb, "halo"), null, "folder"); var ux = Xbox.Game(Path.Combine(xb, "uwp"), null, null);
        T("xbox: a game, its name and its biggest picture", (string)hx["name"] == "Halo" && (string)hx["run"] == @"shell:AppsFolder\Microsoft.Halo_8wekyb3d8bbwe!HaloApp" && ((string)hx["pic"]).EndsWith("Logo.scale-200.png"));
        T("xbox: a store game without a name", (string)ux["name"] == "Racer" && ((string)ux["run"]).EndsWith("!App"));
        T("xbox: no add-ons, other apps or the Xbox app itself", new[] { "addon", "none", "tool", "missing" }.All(d => Xbox.Game(Path.Combine(xb, d), null, "x") == null));
        var xl = Library.Build(new List<Dictionary<string, object>> { hx, ux }, new List<string> { @"C:\XboxGames\Halo\Content\bin\halo.exe", @"C:\Games\halo.exe" }, new List<Dictionary<string, object>>(), p => "Other", p => false).Cast<Dictionary<string, object>>().ToList();
        T("xbox: in my games once", string.Join(",", xl.Select(g => g["name"] + ":" + g["store"])) == "Halo:Xbox,Other:,Racer:Xbox");

        // ---- game pictures
        T("covers: only from the stores, over https", Library.PictureHost("https://cdn1.epicgames.com/a.jpg") && Library.PictureHost("https://cdn2.unrealengine.com/a") && !new[] { null, "", "http://cdn1.epicgames.com/a", "https://epicgames.com.evil.example/a", "https://evilepicgames.com/a", "https://cdn1.epicgames.com:444/a", "https://a@cdn1.epicgames.com/a", "file:///c:/a" }.Any(Library.PictureHost));
        T("covers: only pictures", Library.DataUri(new byte[] { 0xFF, 0xD8, 0xFF, 0, 0, 0, 0, 0, 0, 0, 0, 0 }).StartsWith("data:image/jpeg;") && Library.DataUri(Encoding.ASCII.GetBytes("<html><body></body>")) == null && Library.DataUri(new byte[0]) == null);
        string pics = "[{\"id\":\"i\",\"namespace\":\"n\",\"title\":\"P\",\"categories\":[{\"path\":\"games\"}],\"releaseInfo\":[{\"appId\":\"P\"}],\"keyImages\":[{\"type\":\"DieselGameBoxLogo\",\"url\":\"L\"},{\"type\":\"DieselGameBox\",\"url\":\"W\"},{\"type\":\"DieselGameBoxTall\",\"url\":\"T\"}]}]";
        T("covers: the tall Epic picture", (string)GameSizes.EpicCatalog(Convert.ToBase64String(Encoding.UTF8.GetBytes(pics)))[0]["img"] == "T");

        // ---- leftovers of removed games
        var was = new List<Dictionary<string, object>> { got("Half-Life 2", "Steam", "220", @"C:\S\common\Half-Life 2", "x", 0), got("Kept", "Steam", "5", @"C:\S\common\Kept Game", "x", 0), got("Away", "Steam", "6", @"Z:\S\common\Away", "x", 0) };
        var still = new List<Dictionary<string, object>> { was[1] };
        var gone = Leftovers.Removed(was, still, p => !p.StartsWith("Z:"));
        T("leftovers: only games that are really gone, not an unplugged drive", gone.Count == 1 && (string)gone[0]["name"] == "Half-Life 2");
        string lr = Path.Combine(a[0], "lo");
        foreach (var d in new[] { "HalfLife2", "Valve/half-life 2", "Half-Life 2 Tools", "Kept Game", "Microsoft/HalfLife2", "Steam" }) Directory.CreateDirectory(Path.Combine(lr, d));
        gone.Add(got("Steam", "Steam", "7", @"C:\S\common\Steam", "x", 0)); gone.Add(got("Kept Game", "Epic", "k", @"D:\E\KeptGame", "x", 0)); gone.Add(got("Abc", "Epic", "a", @"D:\E\Abc", "x", 0));
        var lp = Leftovers.Personal(gone, new List<Dictionary<string, object>> { got("Kept", "Steam", "5", @"C:\S\common\Kept Game", "x", 0) }, new[] { lr, Path.Combine(lr, "none") });
        T("leftovers: exact names only, nothing shared or still installed", lp.Count == 2 && lp.All(p => p.Saves && p.Game == "Half-Life 2") && lp.Any(p => p.Path.EndsWith("HalfLife2")) && lp.Any(p => p.Path.EndsWith("half-life 2")));
        foreach (var d in new[] { "common/Old Game", "common/New Game", "common/Steam Controller Configs", "common/Steamworks Shared" }) Directory.CreateDirectory(Path.Combine(lr, d));
        File.WriteAllText(Path.Combine(lr, "appmanifest_9.acf"), "");
        T("leftovers: a game its store still has is not removed", Leftovers.StillMarked(got("New", "Steam", "9", Path.Combine(lr, "common", "New Game"), "x", 0)) && !Leftovers.StillMarked(got("Old", "Steam", "8", Path.Combine(lr, "common", "Old Game"), "x", 0)));
        T("leftovers: Steam folders without a game", string.Join(",", Leftovers.SteamOrphans(lr, new HashSet<string> { "New Game" }).Select(p => p.Game)) == "Old Game");
        string root0 = Path.GetPathRoot(Path.GetFullPath(a[0]));
        T("leftovers: never a drive, a top folder, a relative or odd path", Leftovers.Allowed(Path.GetFullPath(Path.Combine(lr, "HalfLife2"))) && !new[] { null, "", root0, Path.Combine(root0, "Games"), "HalfLife2", Path.Combine(lr, "..", "x"), Path.Combine(lr, "*") }.Any(Leftovers.Allowed));
        T("leftovers: an unknown key removes nothing", Leftovers.Clean(new[] { "x", null, lr }) == 0 && Directory.Exists(lr));
        if (Environment.OSVersion.Platform == PlatformID.Win32NT)
        {
            string bin = Path.GetFullPath(Path.Combine(lr, "Half-Life 2 Tools")); File.WriteAllText(Path.Combine(bin, "save.dat"), "x");
            bool moved = false; var bt = new Thread(() => moved = Leftovers.Recycle(bin)) { IsBackground = true };
            bt.Start(); bt.Join(20000);
            T("leftovers: a folder goes to the Recycle Bin", moved && !Directory.Exists(bin) && Directory.Exists(lr));
            T("covers: the icon of a program", (Library.ExeIcon(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe")) ?? "").StartsWith("data:image/png;"));
        }

        // ---- the End button
        T("end: normal programs and launchers", Gaming.MayEnd(@"D:\Steam\steam.exe") && Gaming.MayEnd(@"C:\Program Files\WindowsApps\Spotify\Spotify.exe"));
        T("end: never Windows, security, anti-cheat, WebView2 or S50", !new[] { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), @"D:\bdagent.exe", @"D:\MsMpEng.exe",
            @"D:\EasyAntiCheat.exe", @"D:\vgc.exe", @"D:\msedgewebview2.exe", App.Exe, "", null, "C:\\a|b.exe" }.Any(Gaming.MayEnd));
        T("end: an unknown name does nothing", !Gaming.End("s50-no-such-program") && !Gaming.End(null));
        if (Environment.OSVersion.Platform == PlatformID.Win32NT)
        {
            string victim = Path.Combine(a[0], "s50victim.exe");
            File.Copy(Path.Combine(Environment.SystemDirectory, "PING.EXE"), victim, true);
            var vp = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(victim, "-n 30 127.0.0.1") { UseShellExecute = false, CreateNoWindow = true });
            Thread.Sleep(500);
            bool lived = !vp.HasExited;
            T("end: really ends the program", lived && Gaming.End("s50victim") && vp.WaitForExit(3000));
        }

        // ---- updates
        string sha, other = new string('a', 64);
        using (var h = SHA256.Create()) sha = BitConverter.ToString(h.ComputeHash(file)).Replace("-", "").ToLowerInvariant();
        const string B = "http://localhost:8803/";
        string url = B + "S50x/S50-Gaming-Center/releases/download/v9.0.9/S50.Gaming.Center.Setup.9.0.9.exe";
        Func<string, string, string> rel = (x, u) => "{\"tag_name\":\"v9.0.9\",\"assets\":[{\"name\":\"S50.Gaming.Center.Setup.9.0.9.exe\",\"size\":13,\"digest\":\"sha256:" + x + "\",\"browser_download_url\":\"" + u + "\"}]}";
        var l = new HttpListener(); l.Prefixes.Add(B); l.Start();
        new Thread(() => { while (true) try {
            var c = l.GetContext(); string p = c.Request.RawUrl; byte[] b = p.EndsWith("latest") ? Encoding.UTF8.GetBytes(release) : file;
            c.Response.OutputStream.Write(b, 0, b.Length); c.Response.Close(); } catch { if (!l.IsListening) return; } }) { IsBackground = true }.Start();
        Directory.CreateDirectory(Path.Combine(a[0], "app")); File.WriteAllText(Path.Combine(a[0], "app", "update.json"), "{\"repo\":\"S50x/S50-Gaming-Center\"}");
        Func<string, bool, Updater> go = (r, allowed) =>
        {
            release = r; ran = null; locked = false;
            var u = new Updater(a[0], "9.0.8") { Api = B + "repos/", Site = B, Allowed = allowed };
            u.Run = (f, args) => { ran = f; try { File.WriteAllText(f, "x"); } catch (IOException) { locked = true; } };
            u.Check(); return u;
        };
        Func<Updater, string> err = u => Js.Str(u.Status(), "error");
        var x1 = go(rel(sha, url), true);
        T("an update runs, from the program folder, locked", x1.Install() && ran.StartsWith(Path.Combine(a[0], "update")) && locked);
        x1 = go(rel(other, url), true); T("a file changed on the way: refused", !x1.Install() && ran == null && err(x1) == "checksum mismatch");
        x1 = go(rel("", url), true); T("no checksum: refused", err(x1) == "no Setup in the release" && !x1.Install() && ran == null && x1.Page() == null);
        x1 = go(rel(sha, B + "x.exe"), true); T("another address: refused", !x1.Install() && ran == null);
        x1 = go(rel(sha, url).Replace("9.0.9", "9.0.8"), true); T("the same version: nothing to install", Js.Str(x1.Status(), "state") == "ok" && !x1.Install() && ran == null);
        x1 = go(rel(sha, url).Replace("9.0.9", "9.0.7"), true); T("an older version: nothing to install", Js.Str(x1.Status(), "state") == "ok" && !x1.Install() && ran == null);
        x1 = go(rel(sha, url), false); T("outside Program Files: only the page opens", Js.Str(x1.Status(), "state") == "newer" && !x1.Install() && ran == null && x1.Page() != null);
        x1 = go(new string(' ', 3 * 1024 * 1024) + "{}", true); T("an oversized answer: refused", err(x1) == "the answer is too large");
        l.Stop();
        Console.WriteLine(ok + " passed, " + bad + " failed");
        return bad == 0 ? 0 : 1;
    }
}