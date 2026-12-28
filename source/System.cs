// S50 Gaming Center - drives and their health, installed games by size, power plans, NVIDIA driver check.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

// ==================================================================== physical drives
static class DriveInfo50
{
    static bool logged;

    public static List<Dictionary<string, object>> Read()
    {
        var list = new List<Dictionary<string, object>>();
        var scope = new ManagementScope(@"\\.\root\Microsoft\Windows\Storage");
        scope.Connect();
        var letters = new Dictionary<int, List<string>>();
        foreach (var p in Query(scope, "SELECT DiskNumber, DriveLetter FROM MSFT_Partition"))
        {
            char c = Convert.ToChar(p["DriveLetter"] ?? '\0');
            if (c < 'A' || c > 'Z') continue;
            int n = Convert.ToInt32(p["DiskNumber"]);
            if (!letters.ContainsKey(n)) letters[n] = new List<string>();
            letters[n].Add(c + ":");
        }
        foreach (var d in Query(scope, "SELECT * FROM MSFT_PhysicalDisk"))
        {
            int bus = Convert.ToInt32(d["BusType"] ?? 0), media = Convert.ToInt32(d["MediaType"] ?? 0), n;
            if (bus == 14 || bus == 15 || !int.TryParse(d["DeviceId"] as string, out n)) continue;      // virtual disks
            var o = new Dictionary<string, object> {
                { "n", n }, { "name", ((d["FriendlyName"] as string) ?? "").Trim() },
                { "bus", bus == 17 ? "NVMe" : bus == 11 ? "SATA" : bus == 7 ? "USB" : "" }, { "kind", media == 3 ? "HDD" : media == 4 ? "SSD" : "" },
                { "size", Math.Round(Convert.ToDouble(d["Size"] ?? 0) / 1e9) }, { "health", Convert.ToInt32(d["HealthStatus"] ?? 5) } };
            Counters(d, o);
            if (bus == 17) NvmeHealth(n, o);
            var vols = new List<object>();
            if (letters.ContainsKey(n))
                foreach (var l in letters[n].OrderBy(x => x))
                    try
                    {
                        var v = new DriveInfo(l);
                        if (!v.IsReady) continue;
                        vols.Add(new Dictionary<string, object> { { "l", l }, { "label", v.VolumeLabel },
                            { "free", Math.Round(v.TotalFreeSpace / 1073741824.0, 1) }, { "total", Math.Round(v.TotalSize / 1073741824.0, 1) } });
                    }
                    catch { }
            o["vols"] = vols;
            list.Add(o);
        }
        list = list.OrderBy(x => (int)x["n"]).ToList();
        if (!logged) { logged = true; Log.Write("drives: " + App.Json.Serialize(list)); }
        return list;
    }

    static List<ManagementObject> Query(ManagementScope s, string q)
    {
        using (var m = new ManagementObjectSearcher(s, new ObjectQuery(q))) return m.Get().Cast<ManagementObject>().ToList();
    }

    // what Windows reports for any drive (needs admin); a drive that does not report a value gives nothing or 0
    static void Counters(ManagementObject disk, Dictionary<string, object> o)
    {
        try
        {
            foreach (ManagementObject r in disk.GetRelated("MSFT_StorageReliabilityCounter"))
            {
                double t = Convert.ToDouble(r["Temperature"] ?? 0);
                if (t > 0 && t < 120) o["temp"] = t;
                if (r["Wear"] != null) o["life"] = Math.Max(0, 100 - Convert.ToDouble(r["Wear"]));
                if (r["PowerOnHours"] != null) o["hours"] = Convert.ToDouble(r["PowerOnHours"]);
            }
        }
        catch { }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr sec, uint disp, uint flags, IntPtr tmpl);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool DeviceIoControl(Microsoft.Win32.SafeHandles.SafeFileHandle h, uint code, byte[] inBuf, int inLen, byte[] outBuf, int outLen, out int ret, IntPtr ov);

    // NVMe health log (read only): the same page every SMART tool shows
    static void NvmeHealth(int n, Dictionary<string, object> o)
    {
        try
        {
            using (var h = CreateFileW(@"\\.\PhysicalDrive" + n, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
            {
                if (h.IsInvalid) return;
                var b = new byte[8 + 40 + 512];
                Action<int, int> put = (at, v) => BitConverter.GetBytes(v).CopyTo(b, at);
                put(0, 50); put(4, 0);                                  // StorageDeviceProtocolSpecificProperty, standard query
                put(8, 3); put(12, 2); put(16, 2); put(20, 0);          // NVMe, log page, health information
                put(24, 40); put(28, 512);                              // data right after this structure
                int ret;
                if (!DeviceIoControl(h, 0x2D1400, b, b.Length, b, b.Length, out ret, IntPtr.Zero) || ret < b.Length) return;
                int p = 8 + BitConverter.ToInt32(b, 24);
                int kelvin = BitConverter.ToUInt16(b, p + 1);
                if (kelvin > 250 && kelvin < 400) o["temp"] = (double)(kelvin - 273);
                o["life"] = (double)Math.Max(0, 100 - b[p + 5]);
                o["written"] = Math.Round(BitConverter.ToUInt64(b, p + 48) * 512000.0 / 1e12, 1);      // TB
                o["hours"] = (double)BitConverter.ToUInt64(b, p + 128);
                if (b[p] != 0) o["warn"] = (int)b[p];
            }
        }
        catch { }
    }
}

// live read / write speed per physical drive
class DriveSpeeds
{
    readonly Dictionary<int, PerformanceCounter[]> counters = new Dictionary<int, PerformanceCounter[]>();
    DateTime scanned = DateTime.MinValue;

    public List<object> Read()
    {
        if ((DateTime.UtcNow - scanned).TotalSeconds > 60) Scan();
        var l = new List<object>();
        foreach (var kv in counters)
            try { l.Add(new Dictionary<string, object> { { "n", kv.Key }, { "r", Math.Round(kv.Value[0].NextValue()) }, { "w", Math.Round(kv.Value[1].NextValue()) } }); } catch { scanned = DateTime.MinValue; }
        return l;
    }

    void Scan()
    {
        scanned = DateTime.UtcNow;
        var names = new PerformanceCounterCategory("PhysicalDisk").GetInstanceNames();
        var now = new HashSet<int>();
        foreach (var name in names)
        {
            int n;
            if (!int.TryParse(name.Split(' ')[0], out n)) continue;
            now.Add(n);
            if (counters.ContainsKey(n) && counters[n][0].InstanceName == name) continue;
            counters[n] = new[] { new PerformanceCounter("PhysicalDisk", "Disk Read Bytes/sec", name, true), new PerformanceCounter("PhysicalDisk", "Disk Write Bytes/sec", name, true) };
        }
        foreach (var gone in counters.Keys.Where(k => !now.Contains(k)).ToList()) counters.Remove(gone);
    }
}

// ==================================================================== installed games by size (Steam + Epic manifests)
static class GameSizes
{
    public static List<object> Read()
    {
        var list = new List<Dictionary<string, object>>();
        try { Steam(list); } catch (Exception e) { Log.Write("steam sizes: " + e.Message); }
        try { Epic(list); } catch (Exception e) { Log.Write("epic sizes: " + e.Message); }
        return list.Where(g => (double)g["gb"] >= 0.1).OrderByDescending(g => (double)g["gb"]).Take(60).Select(g => (object)g).ToList();
    }

    static void Add(List<Dictionary<string, object>> l, string name, double bytes, string folder, string store, long played, string id, string dir, string run)
    {
        l.Add(new Dictionary<string, object> { { "name", name }, { "gb", Math.Round(bytes / 1073741824.0, 1) }, { "drive", folder.Length > 1 ? folder.Substring(0, 2).ToUpperInvariant() : "" }, { "store", store }, { "played", played }, { "id", id }, { "dir", dir }, { "run", run } });
    }

    // S50 deletes nothing itself: Steam asks and removes its game (the same link Steam gives Windows for it), Epic has no
    // such link, so its library opens, and everything else is on the Windows apps page. null: not a valid request.
    public static string UninstallLink(string store, string id)
    {
        if (store == "Steam") return id != null && Regex.IsMatch(id, @"\A[0-9]{1,10}\z") ? "steam://uninstall/" + id : null;
        return store == "Epic" ? "com.epicgames.launcher://store/library" : store == "Windows" ? "ms-settings:appsfeatures" : null;
    }

    static string Vdf(string text, string key)
    {
        var m = Regex.Match(text, "\"" + key + "\"\\s+\"([^\"]*)\"", RegexOptions.IgnoreCase);
        return m.Success ? m.Groups[1].Value : "";
    }

    public static string SteamRoot()
    {
        using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam")) return k == null ? null : k.GetValue("SteamPath") as string;
    }

    public static List<string> SteamApps()
    {
        string root = SteamRoot();
        if (string.IsNullOrEmpty(root)) return new List<string>();
        string lib = Path.Combine(root, "steamapps", "libraryfolders.vdf");
        var roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Path.GetFullPath(root) };
        if (File.Exists(lib))
            foreach (Match m in Regex.Matches(File.ReadAllText(lib), "\"path\"\\s+\"([^\"]+)\"")) roots.Add(Path.GetFullPath(m.Groups[1].Value.Replace(@"\\", @"\")));
        return roots.Select(r => Path.Combine(r, "steamapps")).Where(Directory.Exists).ToList();
    }

    public static HashSet<string> SteamInstallDirs(string apps)
    {
        return new HashSet<string>(Directory.GetFiles(apps, "appmanifest_*.acf").Select(f => Vdf(File.ReadAllText(f), "installdir")), StringComparer.OrdinalIgnoreCase);
    }

    public static void Steam(List<Dictionary<string, object>> l)
    {
        foreach (var apps in SteamApps())
            foreach (var f in Directory.GetFiles(apps, "appmanifest_*.acf"))
            {
                string t = File.ReadAllText(f), name = Vdf(t, "name");
                double size; long played;
                double.TryParse(Vdf(t, "SizeOnDisk"), out size); long.TryParse(Vdf(t, "LastPlayed"), out played);
                if (name == "" || name.StartsWith("Steamworks Common")) continue;
                string id = Path.GetFileNameWithoutExtension(f).Substring("appmanifest_".Length);
                Add(l, name, size, apps, "Steam", played, id, Path.Combine(apps, "common", Vdf(t, "installdir")), Library.SteamLink(id));
            }
    }

    static string EpicData { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Epic"); } }

    public static void Epic(List<Dictionary<string, object>> l)
    {
        string dir = Path.Combine(EpicData, @"EpicGamesLauncher\Data\Manifests");
        var items = new List<Dictionary<string, object>>();
        if (Directory.Exists(dir)) foreach (var f in Directory.GetFiles(dir, "*.item")) items.Add(Js.Load(f));
        // Epic's second list of what is installed: it also has games whose manifest is missing
        var more = Js.List(Js.Load(Path.Combine(EpicData, @"UnrealEngineLauncher\LauncherInstalled.dat")), "InstallationList");
        EpicInstalled(l, items, more, Directory.Exists);
    }

    public static void EpicInstalled(List<Dictionary<string, object>> l, List<Dictionary<string, object>> items, List<Dictionary<string, object>> more, Func<string, bool> exists)
    {
        var apps = new HashSet<string>(items.Select(d => Js.Str(d, "AppName") ?? ""), StringComparer.OrdinalIgnoreCase);
        var dirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var d in items)
        {
            string loc = Js.Str(d, "InstallLocation"), app = Js.Str(d, "AppName"), main = Js.Str(d, "MainGameAppName");
            if (string.IsNullOrEmpty(loc) || !exists(loc)) continue;
            string name = Js.Str(d, "DisplayName");
            if (string.IsNullOrEmpty(name)) name = Leaf(loc);
            bool addon = !string.IsNullOrEmpty(main) && main != app && apps.Contains(main);      // its game is in the list itself
            dirs.Add(Plain(loc));
            Add(l, name, Js.Num(d, "InstallSize") ?? 0, loc, "Epic", 0, app ?? "", loc, addon ? null : Library.EpicLink(Js.Str(d, "CatalogNamespace"), Js.Str(d, "CatalogItemId"), app, "launch"));
            string exe = Js.Str(d, "LaunchExecutable");
            if (!string.IsNullOrEmpty(exe) && exe.IndexOfAny(Path.GetInvalidPathChars()) < 0) l[l.Count - 1]["exe"] = Path.Combine(loc, exe);
        }
        foreach (var d in more)
        {
            string loc = Js.Str(d, "InstallLocation"), app = Js.Str(d, "AppName");
            if (string.IsNullOrEmpty(loc) || string.IsNullOrEmpty(app) || app.StartsWith("UE_") || apps.Contains(app) || !exists(loc) || !dirs.Add(Plain(loc))) continue;
            Add(l, Leaf(loc), 0, loc, "Epic", 0, app, loc, Library.EpicLink(Js.Str(d, "NamespaceId"), Js.Str(d, "ItemId"), app, "launch"));
        }
    }

    static string Plain(string p) { return p.Replace('/', '\\').TrimEnd('\\'); }
    static string Leaf(string p) { p = Plain(p); return p.Substring(p.LastIndexOf('\\') + 1); }

    // Games of the account that are not installed, from the list the Epic launcher keeps on this PC (JSON as base64).
    public static List<Dictionary<string, object>> EpicOwned()
    {
        var f = new FileInfo(Path.Combine(EpicData, @"EpicGamesLauncher\Data\Catalog\catcache.bin"));
        if (!f.Exists || f.Length > 60000000) return new List<Dictionary<string, object>>();
        return EpicCatalog(File.ReadAllText(f.FullName));
    }

    public static List<Dictionary<string, object>> EpicCatalog(string base64)
    {
        var l = new List<Dictionary<string, object>>();
        var json = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = 60000000 };
        var all = json.DeserializeObject(Encoding.UTF8.GetString(Convert.FromBase64String(base64.Trim()))) as object[];
        foreach (var d in (all ?? new object[0]).OfType<Dictionary<string, object>>())
        {
            string name = Js.Str(d, "title");
            if (string.IsNullOrEmpty(name) || Js.Str(Js.Obj(d, "mainGameItem"), "id") != null || !Js.List(d, "categories").Any(c => Js.Str(c, "path") == "games")) continue;
            string app = Js.List(d, "releaseInfo").Select(r => Js.Str(r, "appId")).FirstOrDefault(a => !string.IsNullOrEmpty(a));
            if (app == null) continue;
            Add(l, name, 0, "", "Epic", 0, app, "", Library.EpicLink(Js.Str(d, "namespace"), Js.Str(d, "id"), app, "install"));
            var pics = Js.List(d, "keyImages");
            var pic = pics.FirstOrDefault(p => (Js.Str(p, "type") ?? "").EndsWith("Tall")) ?? pics.FirstOrDefault(p => !(Js.Str(p, "type") ?? "").Contains("Logo"));
            l[l.Count - 1]["img"] = Js.Str(pic, "url");
        }
        return l;
    }
}

// ==================================================================== my games: every game S50 can find, and starting it
static class Library
{
    // The page only gets a key; what it starts comes from this list, never from the page.
    static volatile Dictionary<string, string> targets = new Dictionary<string, string>();

    class Art { public string Url, Exe, Pic; }
    static volatile Dictionary<string, Art> arts = new Dictionary<string, Art>();

    public static string SteamLink(string id) { return Regex.IsMatch(id ?? "", @"\A[0-9]{1,10}\z") ? "steam://rungameid/" + id : null; }

    // Every part is escaped, so nothing in Epic's files can change what the link does. null: no name to start.
    public static string EpicLink(string ns, string item, string app, string action)
    {
        if (string.IsNullOrEmpty(app) || (app + ns + item).Length > 300) return null;
        string id = string.IsNullOrEmpty(ns) || string.IsNullOrEmpty(item) ? Uri.EscapeDataString(app)      // the older, shorter link
            : Uri.EscapeDataString(ns) + "%3A" + Uri.EscapeDataString(item) + "%3A" + Uri.EscapeDataString(app);
        return "com.epicgames.launcher://apps/" + id + "?action=" + action + (action == "launch" ? "&silent=true" : "");
    }

    // Some games only start through a small program next to them.
    public static string Starter(string exe, Func<string, bool> exists)
    {
        int i = exe.IndexOf(@"\riot games\", StringComparison.OrdinalIgnoreCase);
        if (i >= 0) { string riot = exe.Substring(0, i) + @"\Riot Games\Riot Client\RiotClientServices.exe"; if (exists(riot)) return riot; }
        i = exe.IndexOf(@"\xboxgames\", StringComparison.OrdinalIgnoreCase);
        int c = i < 0 ? -1 : exe.IndexOf(@"\content\", i, StringComparison.OrdinalIgnoreCase);
        if (c >= 0) { string xbox = exe.Substring(0, c) + @"\Content\gamelaunchhelper.exe"; if (exists(xbox)) return xbox; }
        return exe;
    }

    public static List<object> Read()
    {
        var found = new List<Dictionary<string, object>>();
        try { GameSizes.Steam(found); } catch (Exception e) { Log.Write("library, steam: " + e.Message); }
        try { GameSizes.Epic(found); } catch (Exception e) { Log.Write("library, epic: " + e.Message); }
        try { Xbox.Read(found); } catch (Exception e) { Log.Write("library, xbox: " + e.Message); }
        var exes = new List<string>();
        try { exes = GameFinder.Installed(GameSettings.Current); } catch (Exception e) { Log.Write("library, windows: " + e.Message); }
        var owned = new List<Dictionary<string, object>>();
        try { owned = GameSizes.EpicOwned(); } catch (Exception e) { Log.Write("library, epic catalog: " + e.Message); }
        Log.Write("library: " + found.Count(g => (string)g["store"] == "Steam") + " steam, " + found.Count(g => (string)g["store"] == "Epic") + " epic, " + owned.Count + " in the epic account, " + found.Count(g => (string)g["store"] == "Xbox") + " xbox, " + exes.Count + " known to windows");
        return Build(found, exes, owned, GameFinder.NiceName, File.Exists);
    }

    public static List<object> Build(List<Dictionary<string, object>> found, List<string> exes, List<Dictionary<string, object>> owned, Func<string, string> nice, Func<string, bool> exists)
    {
        var map = new Dictionary<string, string>(); var art = new Dictionary<string, Art>(); var list = new List<Dictionary<string, object>>();
        Action<string, string, string, object, string, bool> add = (key, name, store, played, run, here) =>
        {
            if (map.ContainsKey(key)) return;
            map[key] = run;
            list.Add(new Dictionary<string, object> { { "key", key }, { "name", name }, { "store", store }, { "played", played }, { "here", here } });
        };
        foreach (var g in found)
        {
            string run = (string)g["run"], name = (string)g["name"], store = (string)g["store"];
            if (run == null || Regex.IsMatch(name, @"\A(Proton |Steam Linux Runtime|Steamworks )")) continue;
            string key = store == "Steam" ? "steam:" + g["id"] : run;
            add(key, name, store, g["played"], run, true);
            var same = store == "Epic" ? owned.FirstOrDefault(o => (string)o["id"] == (string)g["id"]) ?? owned.FirstOrDefault(o => string.Equals((string)o["name"], name, StringComparison.OrdinalIgnoreCase)) : null;
            art[key] = new Art { Url = store == "Steam" ? "https://cdn.cloudflare.steamstatic.com/steam/apps/" + g["id"] + "/library_600x900.jpg" : Js.Str(same, "img"), Exe = Js.Str(g, "exe"), Pic = Js.Str(g, "pic") };
        }
        foreach (var exe in exes)
        {
            string low = exe.ToLowerInvariant(), file = exe.Substring(exe.LastIndexOf('\\') + 1);
            if ((low.Contains(@"\xboxgames\") || low.Contains(@"\windowsapps\")) && found.Any(g => g.ContainsKey("exes") && ((HashSet<string>)g["exes"]).Contains(file))) continue;      // Windows starts it
            if (found.Any(g => exe.StartsWith(((string)g["dir"]).Replace('/', '\\').TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase))) continue;   // the store starts it
            string name = nice(exe);
            if (list.Any(g => (string)g["store"] == "" && string.Equals((string)g["name"], name, StringComparison.OrdinalIgnoreCase))) continue;
            add("exe:" + exe.ToLowerInvariant(), name, "", 0L, Starter(exe, exists), true);
            art["exe:" + exe.ToLowerInvariant()] = new Art { Exe = exe };
        }
        foreach (var g in owned)
        {
            string run = (string)g["run"], name = (string)g["name"];
            if (run == null || found.Any(f => (string)f["store"] == "Epic" && ((string)f["id"] == (string)g["id"] || string.Equals((string)f["name"], name, StringComparison.OrdinalIgnoreCase)))) continue;
            add(run, name, "Epic", 0L, run, false);
            art[run] = new Art { Url = Js.Str(g, "img") };
        }
        targets = map; arts = art;
        return list.OrderByDescending(g => (bool)g["here"]).ThenByDescending(g => Convert.ToInt64(g["played"])).ThenBy(g => (string)g["name"], StringComparer.CurrentCultureIgnoreCase).Take(600).Select(g => (object)g).ToList();
    }

    public static string Target(string key) { string v; return key != null && targets.TryGetValue(key, out v) ? v : null; }

    // through the desktop shell, so a game never gets S50's administrator rights
    public static bool Play(string key)
    {
        string run = Target(key);
        if (run == null || (key.StartsWith("exe:") && !File.Exists(run))) return false;
        Log.Write("play: " + run);
        Safe.ShellOpen(run);
        return true;
    }

    // The picture of a game as a data: address, handed to the page unopened: from Steam's own folder, then from the store's
    // picture server (once, then kept), then the icon of its program. icon: it is that small one.
    public static string Cover(string key, out bool icon)
    {
        icon = false;
        Art a;
        if (key == null || !arts.TryGetValue(key, out a)) return null;
        string src = null;
        try { src = SteamCover(key); } catch { }
        if (src == null) src = Download(a.Url);
        try { if (src == null && a.Pic != null && new FileInfo(a.Pic).Length < 3000000) { src = DataUri(File.ReadAllBytes(a.Pic)); icon = src != null; } } catch { }
        if (src == null && a.Exe != null) { src = ExeIcon(a.Exe); icon = src != null; }
        return src;
    }

    public static bool PictureHost(string url)
    {
        Uri u;
        return Uri.TryCreate(url, UriKind.Absolute, out u) && u.Scheme == "https" && u.IsDefaultPort && u.UserInfo == ""
            && new[] { ".epicgames.com", ".unrealengine.com", ".steamstatic.com" }.Any(h => u.Host.EndsWith(h, StringComparison.OrdinalIgnoreCase));
    }

    // null when it is not a picture
    public static string DataUri(byte[] b)
    {
        string type = b.Length < 12 ? null : b[0] == 0xFF && b[1] == 0xD8 ? "jpeg" : b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E ? "png"
            : Encoding.ASCII.GetString(b, 0, 4) == "RIFF" && Encoding.ASCII.GetString(b, 8, 4) == "WEBP" ? "webp" : null;
        return type == null ? null : "data:image/" + type + ";base64," + Convert.ToBase64String(b);
    }

    static readonly HashSet<string> missing = new HashSet<string>();      // not asked again until S50 starts again
    static string Download(string url)
    {
        if (!PictureHost(url)) return null;
        if (url.IndexOf('?') < 0 && url.IndexOf("steamstatic", StringComparison.Ordinal) < 0) url += "?h=480&quality=medium&resize=1&w=360";      // the size the Epic store shows
        lock (missing) if (missing.Contains(url)) return null;
        try
        {
            string name; using (var sha = System.Security.Cryptography.SHA256.Create()) name = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(url)), 0, 16).Replace("-", "");
            string dir = Path.Combine(Safe.Data, "covers"), file = Path.Combine(dir, name);
            if (File.Exists(file)) return DataUri(File.ReadAllBytes(file));
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var rq = (HttpWebRequest)WebRequest.Create(url);
            rq.Timeout = rq.ReadWriteTimeout = 8000; rq.UserAgent = "Mozilla/5.0"; rq.AllowAutoRedirect = false;
            using (var rs = rq.GetResponse()) using (var s = rs.GetResponseStream()) using (var m = new MemoryStream())
            {
                var b = new byte[65536]; int n;
                while ((n = s.Read(b, 0, b.Length)) > 0) { m.Write(b, 0, n); if (m.Length > 3000000) throw new Exception("too large"); }
                string uri = DataUri(m.ToArray());
                if (uri == null) throw new Exception("not a picture");
                Directory.CreateDirectory(dir); File.WriteAllBytes(file, m.ToArray());
                return uri;
            }
        }
        catch (Exception e) { lock (missing) missing.Add(url); Log.Write("cover: " + e.Message); return null; }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint PrivateExtractIconsW(string file, int index, int cx, int cy, IntPtr[] icons, uint[] ids, uint count, uint flags);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
    public static string ExeIcon(string exe)
    {
        var h = new IntPtr[1];
        try
        {
            if (!File.Exists(exe) || PrivateExtractIconsW(exe, 0, 256, 256, h, new uint[1], 1, 0) == 0 || h[0] == IntPtr.Zero) return null;
            using (var i = System.Drawing.Icon.FromHandle(h[0])) using (var b = i.ToBitmap()) using (var m = new MemoryStream()) { b.Save(m, System.Drawing.Imaging.ImageFormat.Png); return DataUri(m.ToArray()); }
        }
        catch { return null; }
        finally { if (h[0] != IntPtr.Zero) DestroyIcon(h[0]); }
    }

    static string SteamCover(string key)
    {
        if (!key.StartsWith("steam:")) return null;
        string root = GameSizes.SteamRoot(), id = key.Substring(6);
        if (string.IsNullOrEmpty(root)) return null;
        string cache = Path.Combine(root, "appcache", "librarycache"), dir = Path.Combine(cache, id);
        var files = new List<string> { Path.Combine(cache, id + "_library_600x900.jpg") };      // older Steam
        if (Directory.Exists(dir))
            foreach (var n in new[] { "library_600x900.jpg", "library_capsule.jpg" }) files.AddRange(Directory.GetFiles(dir, n, SearchOption.AllDirectories));
        var f = files.Where(File.Exists).Select(x => new FileInfo(x)).FirstOrDefault(x => x.Length > 0 && x.Length < 600000);
        return f == null ? null : DataUri(File.ReadAllBytes(f.FullName));
    }
}

// ==================================================================== Windows power plans
static class PowerPlans
{
    [DllImport("powrprof.dll")] static extern uint PowerEnumerate(IntPtr root, IntPtr scheme, IntPtr sub, uint access, uint index, byte[] buf, ref uint size);
    [DllImport("powrprof.dll")] static extern uint PowerReadFriendlyName(IntPtr root, ref Guid scheme, IntPtr sub, IntPtr setting, byte[] buf, ref uint size);
    [DllImport("powrprof.dll")] static extern uint PowerSetActiveScheme(IntPtr root, ref Guid guid);

    public static List<object> List()
    {
        var active = Gaming.ActivePlan();
        var l = new List<Dictionary<string, object>>();
        for (uint i = 0; i < 64; i++)
        {
            var b = new byte[16]; uint n = 16;
            if (PowerEnumerate(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 16, i, b, ref n) != 0) break;
            var g = new Guid(b);
            var nb = new byte[1024]; uint nn = 1024;
            string name = PowerReadFriendlyName(IntPtr.Zero, ref g, IntPtr.Zero, IntPtr.Zero, nb, ref nn) == 0 ? Encoding.Unicode.GetString(nb, 0, (int)nn).TrimEnd('\0') : g.ToString();
            l.Add(new Dictionary<string, object> { { "id", g.ToString() }, { "name", name }, { "on", g == active } });
        }
        // Windows can hold copies with the same name: show one of them, the active one if there is one
        return l.GroupBy(p => (string)p["name"]).Select(g => (object)(g.FirstOrDefault(p => (bool)p["on"]) ?? g.First())).ToList();
    }

    public static void Set(string id)
    {
        Guid g;
        if (!Guid.TryParse(id, out g) || !List().Cast<Dictionary<string, object>>().Any(p => (string)p["id"] == g.ToString())) return;
        uint r = PowerSetActiveScheme(IntPtr.Zero, ref g);
        Log.Write("power plan set by the user: " + g + (r == 0 ? "" : " failed " + r));
    }
}

// ==================================================================== newest Game Ready driver
// One anonymous request a day to NVIDIA's own driver search. It carries the card family, nothing about this PC or its user.
static class NvidiaDriver
{
    [DllImport("nvml.dll")] static extern int nvmlSystemGetDriverVersion(StringBuilder v, uint len);
    const string Url = "https://gfwsl.geforce.com/services_toolkit/services/com/nvidia/services/AjaxDriverService.php?func=DriverManualLookup&pfid=1040&osID=135&languageCode=1033&isWHQL=1&dch=1&upCRD=0&numberOfResults=1";

    public static Dictionary<string, object> Check()
    {
        var o = new Dictionary<string, object> { { "checked", DateTime.Now.ToString("s") } };
        try
        {
            var sb = new StringBuilder(80);
            if (nvmlSystemGetDriverVersion(sb, 80) == 0) o["installed"] = sb.ToString();
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var rq = (HttpWebRequest)WebRequest.Create(Url);
            rq.Timeout = rq.ReadWriteTimeout = 15000; rq.UserAgent = "Mozilla/5.0";
            string body;
            using (var rs = rq.GetResponse()) body = Safe.ReadText(rs, 2 * 1024 * 1024);
            Parse(body, o);
        }
        catch (Exception e) { o["error"] = e.Message; Log.Write("nvidia driver check: " + e.Message); }
        return o;
    }

    public static void Parse(string body, Dictionary<string, object> o)
    {
        var info = Js.Obj(Js.List(App.Json.Deserialize<Dictionary<string, object>>(body), "IDS").First(), "downloadInfo");
        string latest = Js.Str(info, "Version"), page = Js.Str(info, "DetailsURL") ?? "";
        Version a, b;
        o["latest"] = latest; o["date"] = Js.Str(info, "ReleaseDateTime");
        if (IsNvidia(page)) o["page"] = page;
        o["newer"] = Version.TryParse(latest, out a) && Version.TryParse(Js.Str(o, "installed") ?? "", out b) && a > b;
    }

    static bool IsNvidia(string url)
    {
        Uri u; return Uri.TryCreate(url, UriKind.Absolute, out u) && u.Scheme == "https" && (u.Host == "www.nvidia.com" || u.Host.EndsWith(".nvidia.com"));
    }

    // opened by the desktop shell, so the browser does not inherit administrator rights
    public static void OpenPage(Dictionary<string, object> driver)
    {
        string p = Js.Str(driver, "page");
        if (IsNvidia(p)) Safe.ShellOpen(new Uri(p).AbsoluteUri);
    }
    public static void OpenCleanup() { Safe.ShellOpen("ms-settings:storagesense"); }
}
