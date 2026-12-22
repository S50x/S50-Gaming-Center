// S50 Gaming Center - updates itself from the GitHub releases of the project named in app\update.json.
// Checking is automatic (once a day, can be turned off); installing only happens when the user presses the button.
// Before anything is replaced:
//   the file must come from that project's own release page, match the SHA-256 that GitHub publishes for it,
//   and contain an "S50 Gaming Center.exe" whose version is the one the release promised.
// Windows allows running files to be renamed, so the old version is moved to "previous" and the new one takes its
// place. If any file fails, everything is moved back.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;

[assembly: AssemblyTitle("S50 Gaming Center")]
[assembly: AssemblyProduct("S50 Gaming Center")]
[assembly: AssemblyVersion(App.Version)]
[assembly: AssemblyFileVersion(App.Version)]

class Updater
{
    const string Exe = "S50 Gaming Center.exe";
    const long MaxBytes = 100L * 1024 * 1024;
    // changed by the tests only
    public string Api = "https://api.github.com/repos/", Site = "https://github.com/";

    readonly string root, work, repo, current;
    volatile Dictionary<string, object> status;
    string url, sha, latest;
    long size;
    int busy;

    public Updater(string appRoot, string workDir, string version)
    {
        root = appRoot; work = workDir; current = version;
        repo = Js.Str(Js.Load(Path.Combine(appRoot, "app", "update.json")), "repo") ?? "";
        if (!Regex.IsMatch(repo, @"^[A-Za-z0-9-]+/[A-Za-z0-9._-]+$")) repo = "";
        Set(repo == "" ? "off" : "idle", null);
    }

    public Dictionary<string, object> Status() { return status; }

    // state: off | idle | none (no release yet) | ok | newer | downloading | installing | done | error
    void Set(string state, string error, int pct = 0, string notes = null)
    {
        var old = status;
        status = new Dictionary<string, object> { { "state", state }, { "latest", latest }, { "error", error }, { "pct", pct },
            { "notes", notes ?? (old == null ? null : Js.Str(old, "notes")) } };
    }

    HttpWebRequest Request(string u)
    {
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        var r = (HttpWebRequest)WebRequest.Create(u);
        r.UserAgent = "S50-Gaming-Center"; r.Timeout = 15000; r.ReadWriteTimeout = 30000;
        return r;
    }

    public void Check()
    {
        if (repo == "" || Interlocked.Exchange(ref busy, 1) == 1) return;
        try
        {
            string body;
            var rq = Request(Api + repo + "/releases/latest"); rq.Accept = "application/vnd.github+json";
            using (var rs = rq.GetResponse()) using (var s = new StreamReader(rs.GetResponseStream())) body = s.ReadToEnd();
            var d = App.Json.Deserialize<Dictionary<string, object>>(body);
            Version v, mine = Version.Parse(current);
            string tag = (Js.Str(d, "tag_name") ?? "").TrimStart('v', 'V');
            if (!Version.TryParse(tag, out v)) throw new Exception("release tag is not a version");
            latest = tag; url = sha = null;
            if (v <= mine) { Set("ok", null); return; }
            string name = "S50-Gaming-Center-" + tag + ".zip";
            var a = Js.List(d, "assets").FirstOrDefault(x => Js.Str(x, "name") == name);
            string u = Js.Str(a, "browser_download_url") ?? "", dig = Js.Str(a, "digest") ?? "";
            if (!u.StartsWith(Site + repo + "/releases/download/", StringComparison.OrdinalIgnoreCase)) throw new Exception("the release has no " + name);
            if (!Regex.IsMatch(dig, "^sha256:[0-9a-fA-F]{64}$")) throw new Exception("the release has no checksum");
            url = u; sha = dig.Substring(7); size = (long)(Js.Num(a, "size") ?? 0);
            string notes = Js.Str(d, "body") ?? "";
            Set("newer", null, 0, notes.Length > 600 ? notes.Substring(0, 600) + "…" : notes);
        }
        catch (WebException e)
        {
            var r = e.Response as HttpWebResponse;
            if (r != null && r.StatusCode == HttpStatusCode.NotFound) Set("none", null);
            else { Set("error", e.Message); Log.Write("update check: " + e.Message); }
        }
        catch (Exception e) { Set("error", e.Message); Log.Write("update check: " + e.Message); }
        finally { busy = 0; }
    }

    // true = the new files are in place and the app has to restart
    public bool Install()
    {
        if (url == null || Interlocked.Exchange(ref busy, 1) == 1) return false;
        string zip = Path.Combine(work, "update.zip"), dir = Path.Combine(work, "new");
        try
        {
            Set("downloading", null);
            Directory.CreateDirectory(work);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Download(zip);
            using (var f = File.OpenRead(zip)) using (var h = SHA256.Create())
                if (!string.Equals(BitConverter.ToString(h.ComputeHash(f)).Replace("-", ""), sha, StringComparison.OrdinalIgnoreCase)) throw new Exception("checksum mismatch");
            Set("installing", null, 100);
            Extract(zip, dir);
            string exe = Path.Combine(dir, Exe);
            if (!File.Exists(exe) || Version.Parse(FileVersionInfo.GetVersionInfo(exe).FileVersion).ToString(3) != Version.Parse(latest).ToString(3)) throw new Exception("the package does not contain version " + latest);
            Swap(dir);
            Log.Write("updated " + current + " -> " + latest);
            Set("done", null, 100);
            return true;
        }
        catch (Exception e) { Set("error", e.Message); Log.Write("update: " + e.Message); return false; }
        finally
        {
            try { File.Delete(zip); } catch { }
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
            busy = 0;
        }
    }

    void Download(string file)
    {
        using (var rs = Request(url).GetResponse()) using (var s = rs.GetResponseStream()) using (var o = File.Create(file))
        {
            var b = new byte[81920]; long got = 0; int n, last = -1;
            while ((n = s.Read(b, 0, b.Length)) > 0)
            {
                got += n;
                if (got > MaxBytes) throw new Exception("the file is too large");
                o.Write(b, 0, n);
                int pct = size > 0 ? (int)Math.Min(99, got * 100 / size) : 0;
                if (pct != last) { last = pct; Set("downloading", null, pct); }
            }
        }
    }

    static void Extract(string zip, string dir)
    {
        string full = Path.GetFullPath(dir) + "\\";
        using (var z = ZipFile.OpenRead(zip))
        {
            if (z.Entries.Sum(e => e.Length) > 3 * MaxBytes) throw new Exception("the package is too large");
            foreach (var e in z.Entries)
            {
                string to = Path.GetFullPath(Path.Combine(dir, e.FullName));
                if (!to.StartsWith(full, StringComparison.OrdinalIgnoreCase)) throw new Exception("the package has a path outside its folder");
                if (e.Name == "") continue;
                Directory.CreateDirectory(Path.GetDirectoryName(to));
                e.ExtractToFile(to, true);
            }
        }
    }

    void Swap(string dir)
    {
        string prev = Path.Combine(root, "previous");
        if (Directory.Exists(prev)) Directory.Delete(prev, true);
        var done = new List<string>();        // relative paths, in order
        try
        {
            foreach (var f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
            {
                string rel = f.Substring(dir.Length).TrimStart('\\'), to = Path.Combine(root, rel), old = Path.Combine(prev, rel);
                done.Add(rel);
                if (File.Exists(to)) { Directory.CreateDirectory(Path.GetDirectoryName(old)); File.Move(to, old); }
                Directory.CreateDirectory(Path.GetDirectoryName(to));
                File.Copy(f, to);
            }
        }
        catch
        {
            foreach (var rel in Enumerable.Reverse(done))
                try
                {
                    string to = Path.Combine(root, rel), old = Path.Combine(prev, rel);
                    if (File.Exists(old)) { File.Delete(to); File.Move(old, to); }
                }
                catch (Exception e) { Log.Write("update, moving back " + rel + ": " + e.Message); }
            throw;
        }
    }
}
