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

    static void Add(List<Dictionary<string, object>> l, string name, double bytes, string folder, string store, long played, string id)
    {
        l.Add(new Dictionary<string, object> { { "name", name }, { "gb", Math.Round(bytes / 1073741824.0, 1) }, { "drive", folder.Length > 1 ? folder.Substring(0, 2).ToUpperInvariant() : "" }, { "store", store }, { "played", played }, { "id", id } });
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

    static void Steam(List<Dictionary<string, object>> l)
    {
        string root;
        using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam")) root = k == null ? null : k.GetValue("SteamPath") as string;
        if (string.IsNullOrEmpty(root)) return;
        string lib = Path.Combine(root, "steamapps", "libraryfolders.vdf");
        var roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Path.GetFullPath(root) };
        if (File.Exists(lib))
            foreach (Match m in Regex.Matches(File.ReadAllText(lib), "\"path\"\\s+\"([^\"]+)\"")) roots.Add(Path.GetFullPath(m.Groups[1].Value.Replace(@"\\", @"\")));
        foreach (var r in roots)
        {
            string apps = Path.Combine(r, "steamapps");
            if (!Directory.Exists(apps)) continue;
            foreach (var f in Directory.GetFiles(apps, "appmanifest_*.acf"))
            {
                string t = File.ReadAllText(f), name = Vdf(t, "name");
                double size; long played;
                double.TryParse(Vdf(t, "SizeOnDisk"), out size); long.TryParse(Vdf(t, "LastPlayed"), out played);
                if (name == "" || name.StartsWith("Steamworks Common")) continue;
                Add(l, name, size, r, "Steam", played, Path.GetFileNameWithoutExtension(f).Substring("appmanifest_".Length));
            }
        }
    }

    static void Epic(List<Dictionary<string, object>> l)
    {
        string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Epic\EpicGamesLauncher\Data\Manifests");
        if (!Directory.Exists(dir)) return;
        foreach (var f in Directory.GetFiles(dir, "*.item"))
        {
            var d = Js.Load(f);
            string name = Js.Str(d, "DisplayName"), loc = Js.Str(d, "InstallLocation");
            if (name == null || loc == null || !Directory.Exists(loc)) continue;
            Add(l, name, Js.Num(d, "InstallSize") ?? 0, loc, "Epic", 0, "");
        }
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
