// S50 Gaming Center - what stays behind after a game was uninstalled: finding it, and moving the user's choice to the Recycle Bin.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;

static class Leftovers
{
    public class Place { public string Path, Game; public bool Saves; }     // Saves: may hold the player's progress

    // The page only gets keys. What can be moved is this list and nothing else.
    static volatile Dictionary<string, Place> places = new Dictionary<string, Place>();
    static readonly object gate = new object();

    // Folder names that belong to more than one program, whatever a game is called
    static readonly HashSet<string> Shared = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
        "steam", "epic", "epicgames", "epicgameslauncher", "microsoft", "windows", "google", "nvidia", "nvidiacorporation", "amd", "intel", "mozilla", "adobe", "discord", "packages", "programs", "temp",
        "common", "content", "binaries", "game", "games", "mygames", "savedgames", "data", "local", "roaming", "documents", "launcher", "unity", "unrealengine", "ubisoft", "electronicarts", "rockstargames", "riotgames", "s50gamingcenter" };

    // letters and digits only, so "Half-Life 2" and "HalfLife2" are the same
    public static string Plain(string s) { return new string((s ?? "").Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant(); }

    static IEnumerable<string> Names(Dictionary<string, object> g)
    {
        string dir = (Js.Str(g, "dir") ?? "").Replace('/', '\\').TrimEnd('\\');
        return new[] { Plain(Js.Str(g, "name")), Plain(dir.Substring(dir.LastIndexOf('\\') + 1)) }.Where(n => n.Length >= 4 && !Shared.Contains(n)).Distinct();
    }

    static string Id(Dictionary<string, object> g) { return Js.Str(g, "store") + "|" + (Js.Str(g, "dir") ?? "").Replace('/', '\\').TrimEnd('\\').ToLowerInvariant(); }

    // before: installed the last time S50 looked, or removed since. now: installed. Returns the removed ones.
    public static List<Dictionary<string, object>> Removed(List<Dictionary<string, object>> before, List<Dictionary<string, object>> now, Func<string, bool> driveThere)
    {
        var here = new HashSet<string>(now.Select(Id));
        return before.Where(g => !string.IsNullOrEmpty(Js.Str(g, "dir")) && !here.Contains(Id(g)) && driveThere(Js.Str(g, "dir"))).ToList();
    }

    // the store's own mark is still there: not removed, its list just could not be read this time
    public static bool StillMarked(Dictionary<string, object> g)
    {
        try
        {
            string dir = Js.Str(g, "dir").Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
            if (Js.Str(g, "store") == "Epic") return Directory.Exists(Path.Combine(dir, ".egstore"));
            return File.Exists(Path.Combine(dir, "..", "..", "appmanifest_" + Js.Str(g, "id") + ".acf"));
        }
        catch { return true; }
    }

    static bool Link(string dir) { try { return (File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0; } catch { return true; } }
    static string[] Dirs(string dir) { try { return Directory.Exists(dir) ? Directory.GetDirectories(dir).Where(d => !Link(d)).ToArray() : new string[0]; } catch { return new string[0]; } }

    // Settings and saves: only folders with exactly the game's name, directly in a root or one level down (Company\Game).
    public static List<Place> Personal(List<Dictionary<string, object>> removed, List<Dictionary<string, object>> now, IEnumerable<string> roots)
    {
        var keep = new HashSet<string>(now.SelectMany(Names));
        var want = new Dictionary<string, string>();
        foreach (var g in removed) foreach (var n in Names(g)) if (!keep.Contains(n)) want[n] = Js.Str(g, "name");
        var l = new List<Place>(); string game;
        if (want.Count == 0) return l;
        foreach (var root in roots)
            foreach (var d in Dirs(root))
            {
                string n = Plain(Path.GetFileName(d));
                if (want.TryGetValue(n, out game)) { l.Add(new Place { Path = d, Game = game, Saves = true }); continue; }
                if (n == "microsoft" || n == "packages" || n == "temp") continue;
                foreach (var sub in Dirs(d)) if (want.TryGetValue(Plain(Path.GetFileName(sub)), out game)) l.Add(new Place { Path = sub, Game = game, Saves = true });
            }
        return l;
    }

    // Folders in a Steam library that belong to no installed game
    public static List<Place> SteamOrphans(string apps, HashSet<string> installDirs)
    {
        return Dirs(Path.Combine(apps, "common")).Where(d => !installDirs.Contains(Path.GetFileName(d)) && !Regex.IsMatch(Path.GetFileName(d), @"\A(Steam |Steamworks |SteamVR|Proton)", RegexOptions.IgnoreCase))
            .Select(d => new Place { Path = d, Game = Path.GetFileName(d) }).ToList();
    }

    static string StoreFile { get { return Path.Combine(Safe.Data, "installed.json"); } }

    public static List<object> Find()
    {
        lock (gate)
        {
            var now = new List<Dictionary<string, object>>();
            // a store that could not be read must not look like "everything was removed"
            GameSizes.Steam(now); GameSizes.Epic(now);
            var old = Js.Load(StoreFile);
            var removed = Removed(Js.List(old, "games").Concat(Js.List(old, "removed")).ToList(), now, d => { try { return Directory.Exists(Path.GetPathRoot(d.Replace('/', '\\'))); } catch { return false; } });
            var slim = new Func<Dictionary<string, object>, Dictionary<string, object>>(g => new Dictionary<string, object> { { "name", Js.Str(g, "name") }, { "store", Js.Str(g, "store") }, { "dir", Js.Str(g, "dir") }, { "id", Js.Str(g, "id") } });
            removed = removed.Where(g => !StillMarked(g)).GroupBy(Id).Select(x => x.First()).Take(200).ToList();
            Js.Save(StoreFile, new Dictionary<string, object> { { "games", now.Select(slim).ToList() }, { "removed", removed.Select(slim).ToList() } });

            var found = new List<Place>();
            foreach (var apps in GameSizes.SteamApps())
            {
                found.AddRange(SteamOrphans(apps, GameSizes.SteamInstallDirs(apps)));
                foreach (var g in removed.Where(g => Js.Str(g, "store") == "Steam" && Regex.IsMatch(Js.Str(g, "id") ?? "", @"\A[1-9][0-9]{0,9}\z")))
                    foreach (var part in new[] { "shadercache", @"workshop\content" })
                        found.Add(new Place { Path = Path.Combine(apps, part, Js.Str(g, "id")), Game = Js.Str(g, "name") });
            }
            foreach (var g in removed.Where(g => Js.Str(g, "store") == "Epic"))
            {
                string d = Js.Str(g, "dir").Replace('/', '\\').TrimEnd('\\');
                if (Names(g).Any()) found.Add(new Place { Path = d, Game = Js.Str(g, "name") });
            }
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            found.AddRange(Personal(removed, now, new[] { local, local + "Low", Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), docs, Path.Combine(docs, "My Games"), Path.Combine(home, "Saved Games") }));

            var map = new Dictionary<string, Place>(); var list = new List<Dictionary<string, object>>();
            var used = now.Select(g => (Js.Str(g, "dir") ?? "").Replace('/', '\\').TrimEnd('\\') + "\\").Where(d => d.Length > 3).ToList();
            foreach (var p in found.GroupBy(p => p.Path, StringComparer.OrdinalIgnoreCase).Select(x => x.First()))
            {
                if (!Directory.Exists(p.Path) || !Allowed(p.Path) || used.Any(u => u.StartsWith(p.Path + "\\", StringComparison.OrdinalIgnoreCase) || (p.Path + "\\").StartsWith(u, StringComparison.OrdinalIgnoreCase))) continue;
                string key = Guid.NewGuid().ToString("N");
                map[key] = p;
                list.Add(new Dictionary<string, object> { { "key", key }, { "game", p.Game }, { "path", p.Path }, { "mb", Math.Round(Size(p.Path) / 1048576.0, 1) }, { "saves", p.Saves } });
            }
            places = map;
            return list.OrderBy(x => (bool)x["saves"]).ThenByDescending(x => (double)x["mb"]).Select(x => (object)x).ToList();
        }
    }

    // never a drive, a link (it could lead anywhere), Windows, or something right under a drive that is not a folder in a folder
    public static bool Allowed(string path)
    {
        if (string.IsNullOrEmpty(path) || !Path.IsPathRooted(path) || path.IndexOf('\0') >= 0 || path.IndexOfAny(new[] { '*', '?' }) >= 0) return false;
        string full = Path.GetFullPath(path);
        if (!string.Equals(full, path, StringComparison.OrdinalIgnoreCase)) return false;
        string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        if (win != "" && (full + "\\").StartsWith(win + "\\", StringComparison.OrdinalIgnoreCase)) return false;
        var up = Directory.GetParent(full);
        if (up == null || up.Parent == null) return false;
        for (var d = new DirectoryInfo(full); d != null && d.Parent != null; d = d.Parent) if (Link(d.FullName)) return false;
        return true;
    }

    static double Size(string dir)
    {
        double sum = 0; var todo = new Stack<string>(); todo.Push(dir);
        var stop = DateTime.UtcNow.AddSeconds(5);
        while (todo.Count > 0 && DateTime.UtcNow < stop)
        {
            string d = todo.Pop();
            try { foreach (var f in new DirectoryInfo(d).GetFiles()) sum += f.Length; } catch { }
            foreach (var s in Dirs(d)) todo.Push(s);
        }
        return sum;
    }

    // Returns how many of the chosen folders are gone.
    public static int Clean(IEnumerable<string> keys)
    {
        lock (gate)
        {
            int n = 0;
            foreach (var k in keys)
            {
                Place p;
                if (k == null || !places.TryGetValue(k, out p) || !Directory.Exists(p.Path) || !Allowed(p.Path)) continue;
                bool ok = Recycle(p.Path);
                Log.Write("leftovers: " + p.Path + (ok ? " moved to the Recycle Bin" : " could not be moved"));
                if (ok) n++;
            }
            return n;
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct FileOp { public IntPtr Owner; public uint Func; public string From, To; public ushort Flags; public int Aborted; public IntPtr Names; public string Title; }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHFileOperationW(ref FileOp op);

    // Undo + no question + no error window, but Windows does ask when something is too big for the bin and would be gone for good.
    public static bool Recycle(string path)
    {
        if (IntPtr.Size != 8) return false;       // the structure above is the 64-bit one
        int r = -1; bool aborted = false;
        var t = new Thread(() =>
        {
            try { var op = new FileOp { Func = 3, From = path + "\0", Flags = 0x40 | 0x10 | 0x400 | 0x4 | 0x4000 }; r = SHFileOperationW(ref op); aborted = op.Aborted != 0; }
            catch (Exception e) { Log.Write("recycle: " + e.Message); }
        });
        t.SetApartmentState(ApartmentState.STA); t.IsBackground = true; t.Start(); t.Join();
        return r == 0 && !aborted && !Directory.Exists(path);
    }
}
