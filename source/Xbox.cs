// S50 Gaming Center - games installed by the Xbox app and the Microsoft Store. Reading only; Windows itself starts them.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

static class Xbox
{
    const string Repo = @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages";
    static readonly string[] NotGames = { "Microsoft.GamingApp", "Microsoft.GamingServices", "Microsoft.Xbox", "Microsoft.GameInput" };

    public static void Read(List<Dictionary<string, object>> l)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // what Windows has registered for this user, wherever it is installed
        try
        {
            using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Repo))
                if (k != null)
                    foreach (var full in k.GetSubKeyNames())
                        using (var p = k.OpenSubKey(full))
                            try
                            {
                                string dir = p == null ? null : p.GetValue("PackageRootFolder") as string, fam = Family(full);
                                if (string.IsNullOrEmpty(dir) || fam == null || seen.Contains(fam)) continue;
                                var g = Game(dir, fam, Text(p.GetValue("DisplayName") as string));
                                if (g != null) { seen.Add(fam); l.Add(g); }
                            }
                            catch (Exception e) { Log.Write("xbox " + full + ": " + e.Message); }
        }
        catch (Exception e) { Log.Write("xbox list: " + e.Message); }
        // and the game folders of the Xbox app on every drive
        foreach (var d in DriveInfo.GetDrives())
            try
            {
                if (d.DriveType != DriveType.Fixed || !d.IsReady) continue;
                foreach (var root in Roots(d.RootDirectory.FullName))
                    foreach (var dir in Directory.GetDirectories(root))
                        try
                        {
                            string content = Path.Combine(dir, "Content");
                            var g = Game(content, null, Path.GetFileName(dir));
                            if (g != null && seen.Add((string)g["id"])) l.Add(g);
                        }
                        catch (Exception e) { Log.Write("xbox folder: " + e.Message); }
            }
            catch (Exception e) { Log.Write("xbox drive: " + e.Message); }
    }

    // The Xbox app leaves a small file on each drive that names its folder there; XboxGames is the usual one.
    static IEnumerable<string> Roots(string drive)
    {
        var l = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Path.Combine(drive, "XboxGames") };
        string mark = Path.Combine(drive, ".GamingRoot");
        if (File.Exists(mark) && new FileInfo(mark).Length < 4096) { string named = GamingRoot(File.ReadAllBytes(mark)); if (named != null) l.Add(Path.Combine(drive, named)); }
        return l.Where(Directory.Exists).ToList();
    }

    // "RGBX", a count, then folder names in UTF-16. null when it is anything but a folder on that drive.
    public static string GamingRoot(byte[] b)
    {
        if (b.Length < 12 || Encoding.ASCII.GetString(b, 0, 4) != "RGBX") return null;
        string s = Encoding.Unicode.GetString(b, 8, (b.Length - 8) / 2 * 2).Split('\0')[0].Trim('\\', '/');
        return s == "" || s.Contains("..") || s.IndexOfAny(new[] { ':', '*', '?', '"', '<', '>', '|' }) >= 0 ? null : s;
    }

    // Name_1.0.0.0_x64__8wekyb3d8bbwe -> Name_8wekyb3d8bbwe
    public static string Family(string full)
    {
        var p = (full ?? "").Split('_');
        return p.Length == 5 && Regex.IsMatch(p[0] + "_" + p[4], @"\A[A-Za-z0-9.-]{3,50}_[a-z0-9]{13}\z") ? p[0] + "_" + p[4] : null;
    }

    // How Windows makes the last part of the name out of the publisher
    public static string PublisherId(string publisher)
    {
        byte[] h; using (var sha = SHA256.Create()) h = sha.ComputeHash(Encoding.Unicode.GetBytes(publisher));
        string bits = string.Concat(h.Take(8).Select(x => Convert.ToString(x, 2).PadLeft(8, '0'))) + "0";
        return new string(Enumerable.Range(0, 13).Select(i => "0123456789abcdefghjkmnpqrstvwxyz"[Convert.ToInt32(bits.Substring(i * 5, 5), 2)]).ToArray());
    }

    static XmlDocument Xml(string file)
    {
        if (!File.Exists(file) || new FileInfo(file).Length > 2000000) return null;
        var d = new XmlDocument { XmlResolver = null };
        using (var r = XmlReader.Create(file, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null })) d.Load(r);
        return d;
    }

    static string At(XmlDocument d, string element, string attribute)
    {
        if (d == null) return null;
        foreach (XmlNode n in d.SelectNodes("//*[local-name()='" + element + "']"))
        {
            var a = n.Attributes == null ? null : n.Attributes[attribute];
            if (a != null && a.Value != "") return a.Value;
        }
        return null;
    }

    // null when the folder holds no game that can be started
    public static Dictionary<string, object> Game(string dir, string family, string name)
    {
        string cfg = Path.Combine(dir, "MicrosoftGame.config");
        bool gdk = File.Exists(cfg);
        if (!gdk && !File.Exists(Path.Combine(dir, "xboxservices.config"))) return null;
        var c = gdk ? Xml(cfg) : null;
        XmlDocument m = null; try { m = Xml(Path.Combine(dir, "AppxManifest.xml")); } catch { }
        string id = At(m, "Identity", "Name") ?? At(c, "Identity", "Name"), pub = At(m, "Identity", "Publisher") ?? At(c, "Identity", "Publisher");
        if (family == null && id != null && pub != null) family = id + "_" + PublisherId(pub);
        string app = At(m, "Application", "Id") ?? At(c, "Executable", "Id") ?? (At(c, "Executable", "Name") != null ? "Game" : null);
        string run = Link(family, app);
        if (run == null || NotGames.Any(n => family.StartsWith(n, StringComparison.OrdinalIgnoreCase))) return null;

        string shown = At(c, "ShellVisuals", "DefaultDisplayName");
        if (string.IsNullOrEmpty(shown) || shown.StartsWith("ms-resource", StringComparison.OrdinalIgnoreCase)) shown = name;
        if (string.IsNullOrEmpty(shown)) shown = family.Substring(0, family.LastIndexOf('_')).Split('.').Last();
        var exes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (c != null) foreach (XmlNode n in c.SelectNodes("//*[local-name()='Executable']")) if (n.Attributes["Name"] != null) exes.Add(n.Attributes["Name"].Value.Split('\\', '/').Last());
        string main = At(m, "Application", "Executable"); if (main != null) exes.Add(main.Split('\\', '/').Last());
        return new Dictionary<string, object> { { "name", shown }, { "store", "Xbox" }, { "id", family }, { "dir", dir }, { "run", run }, { "played", 0L }, { "exes", exes },
            { "pic", Picture(dir, new[] { At(c, "ShellVisuals", "Square480x480Logo"), At(c, "ShellVisuals", "Square150x150Logo"), At(m, "VisualElements", "Square150x150Logo"), At(c, "ShellVisuals", "StoreLogo") }) } };
    }

    public static string Link(string family, string app)
    {
        return Regex.IsMatch(family ?? "", @"\A[A-Za-z0-9.-]{3,50}_[a-z0-9]{13}\z") && Regex.IsMatch(app ?? "", @"\A[A-Za-z0-9._-]{1,64}\z") ? @"shell:AppsFolder\" + family + "!" + app : null;
    }

    // Store pictures often exist only as Logo.scale-200.png: the biggest one of that name. Only inside the game's folder.
    static string Picture(string dir, string[] names)
    {
        foreach (var n in names.Where(x => !string.IsNullOrEmpty(x) && !x.Contains("..") && !x.Contains(":")))
            try
            {
                string f = Path.Combine(dir, n.Replace('\\', Path.DirectorySeparatorChar).TrimStart(Path.DirectorySeparatorChar)), at = Path.GetDirectoryName(f);
                if (File.Exists(f)) return f;
                if (!Directory.Exists(at)) continue;
                var best = new DirectoryInfo(at).GetFiles(Path.GetFileNameWithoutExtension(f) + ".*" + Path.GetExtension(f)).Where(x => x.Length < 3000000).OrderByDescending(x => x.Length).FirstOrDefault();
                if (best != null) return best.FullName;
            }
            catch { }
        return null;
    }

    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)] static extern int SHLoadIndirectString(string source, StringBuilder text, int size, IntPtr reserved);
    // Windows stores many names as a pointer into the package: @{...ms-resource://...}
    static string Text(string s)
    {
        if (string.IsNullOrEmpty(s) || !s.StartsWith("@{")) return s != null && s.StartsWith("ms-resource") ? null : s;
        try { var b = new StringBuilder(512); return SHLoadIndirectString(s, b, b.Capacity, IntPtr.Zero) == 0 && b.Length > 0 ? b.ToString() : null; } catch { return null; }
    }
}
