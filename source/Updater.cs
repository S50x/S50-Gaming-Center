// S50 Gaming Center - looks for a newer version in the GitHub releases of the project named in app\update.json.
// A version only counts when updates\<version>.sig in the project approves its SHA-256 with the owner's key (UpdateKey.cs).
// GitHub never has that key, so somebody who takes over the account can not send out an update.
// Nothing installs until the user presses the button. Then the Setup is downloaded, its SHA-256 is compared with the
// approved one, and it is run with a visible progress window. The Setup closes S50, installs and starts it again;
// the app never replaces its own files.
// The download goes into the program folder, which only administrators can write, so nothing can be put beside the Setup.
// Without administrator rights, or outside Program Files, the button opens the release page instead.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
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
    // changed by the tests only
    public string Api = "https://api.github.com/repos/", Site = "https://github.com/", Raw = "https://raw.githubusercontent.com/", Key = UpdateKey.Modulus;

    public string Folder;
    public bool Allowed;

    readonly string repo, current;
    volatile Dictionary<string, object> status;
    string url, sha;
    long size;
    int busy;

    public Updater(string appRoot, string version)
    {
        current = version;
        Folder = Path.Combine(appRoot, "update"); Allowed = Log.IsAdmin && Safe.InProgramFiles(appRoot);
        repo = Js.Str(Js.Load(Path.Combine(appRoot, "app", "update.json")), "repo") ?? "";
        if (!Regex.IsMatch(repo, @"^[A-Za-z0-9-]+/[A-Za-z0-9._-]+$")) repo = "";
        Set(repo == "" ? "off" : "idle", null, null, null);
    }

    public Dictionary<string, object> Status() { return status; }

    // state: off | idle | none (no release yet) | ok | newer | downloading | installing | error
    // setup: the release has a verified Setup; without one the button opens the release page
    void Set(string state, string error, string latest, string notes, int pct = 0)
    {
        status = new Dictionary<string, object> { { "state", state }, { "latest", latest }, { "error", error }, { "notes", notes }, { "pct", pct }, { "setup", url != null } };
    }

    public void Check()
    {
        if (repo == "" || Interlocked.Exchange(ref busy, 1) == 1) return;
        try
        {
            Cleanup();
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var d = App.Json.Deserialize<Dictionary<string, object>>(Get(Api + repo + "/releases/latest", 2 * 1024 * 1024));
            Version v; url = sha = null;
            string tag = (Js.Str(d, "tag_name") ?? "").TrimStart('v', 'V');
            if (!Regex.IsMatch(tag, @"^\d+\.\d+\.\d+$") || !Version.TryParse(tag, out v)) throw new Exception("release tag is not a version");
            if (v <= Version.Parse(current)) { Set("ok", null, tag, null); return; }
            string name = "S50.Gaming.Center.Setup." + tag + ".exe", want = Site + repo + "/releases/download/v" + tag + "/" + name;
            foreach (var a in Js.List(d, "assets"))
                if (Js.Str(a, "name") == name && Js.Str(a, "browser_download_url") == want && Regex.IsMatch(Js.Str(a, "digest") ?? "", "^sha256:[0-9a-fA-F]{64}$"))
                { sha = Js.Str(a, "digest").Substring(7); size = (long)(Js.Num(a, "size") ?? 0); }
            string sig = null;
            try { sig = Get(Raw + repo + "/main/updates/" + tag + ".sig", 4096); }
            catch (WebException e) { var r = e.Response as HttpWebResponse; if (r == null || r.StatusCode != HttpStatusCode.NotFound) throw; }
            if (sha == null || sig == null) { Set("error", "not approved yet", null, null); Log.Write("update check: " + tag + " is not approved yet"); return; }
            if (!Approved(tag, sha, sig, Key)) { sha = null; Set("error", "wrong signature", null, null); Log.Write("update check: the signature of " + tag + " is WRONG"); return; }
            if (Allowed) url = want;
            string notes = Js.Str(d, "body") ?? "";
            Set("newer", null, tag, notes.Length > 600 ? notes.Substring(0, 600) + "…" : notes);
        }
        catch (WebException e)
        {
            var r = e.Response as HttpWebResponse;
            if (r != null && r.StatusCode == HttpStatusCode.NotFound) Set("none", null, null, null);
            // GitHub allows 60 anonymous requests an hour per internet connection
            else if (r != null && (r.StatusCode == HttpStatusCode.Forbidden || (int)r.StatusCode == 429)) { Set("error", "github is busy", null, null); Log.Write("update check: request limit reached"); }
            else { Set("error", e.Message, null, null); Log.Write("update check: " + e.Message); }
        }
        catch (Exception e) { Set("error", e.Message, null, null); Log.Write("update check: " + e.Message); }
        finally { busy = 0; }
    }

    static string Get(string address, int max)
    {
        var rq = (HttpWebRequest)WebRequest.Create(address);
        rq.UserAgent = "S50-Gaming-Center"; rq.Accept = "application/vnd.github+json, */*"; rq.Timeout = 15000; rq.ReadWriteTimeout = 30000;
        using (var rs = rq.GetResponse()) return Safe.ReadText(rs, max);
    }

    // The version is part of what is signed, so an old approved Setup can not be passed off as a new version.
    public static bool Approved(string version, string sha256, string signature, string modulus)
    {
        try
        {
            byte[] m = Convert.FromBase64String(modulus);
            if (m.Length < 384) return false;
            using (var rsa = new RSACng())
            {
                rsa.ImportParameters(new RSAParameters { Modulus = m, Exponent = new byte[] { 1, 0, 1 } });
                return rsa.VerifyData(System.Text.Encoding.ASCII.GetBytes("S50 Gaming Center\n" + version + "\n" + sha256.ToLowerInvariant()),
                    Convert.FromBase64String(signature.Trim()), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            }
        }
        catch { return false; }
    }

    // the Setup of the last update is not needed once this version runs
    void Cleanup() { try { if (Allowed && Directory.Exists(Folder)) Directory.Delete(Folder, true); } catch { } }

    // true = the Setup is running and S50 should close
    public bool Install()
    {
        if (url == null || Interlocked.Exchange(ref busy, 1) == 1) return false;
        string latest = Js.Str(status, "latest"), notes = Js.Str(status, "notes");
        try
        {
            Set("downloading", null, latest, notes);
            string dir = Path.Combine(Folder, Guid.NewGuid().ToString("N")), file = Path.Combine(dir, "S50.Gaming.Center.Setup." + latest + ".exe");
            Directory.CreateDirectory(dir);
            var rq = (HttpWebRequest)WebRequest.Create(url);
            rq.UserAgent = "S50-Gaming-Center"; rq.Timeout = 15000; rq.ReadWriteTimeout = 30000;
            using (var rs = rq.GetResponse()) using (var s = rs.GetResponseStream()) using (var o = File.Create(file))
            {
                var b = new byte[81920]; long got = 0; int n, last = 0;
                while ((n = s.Read(b, 0, b.Length)) > 0)
                {
                    got += n;
                    if (got > 200L * 1024 * 1024) throw new Exception("the file is too large");
                    o.Write(b, 0, n);
                    int pct = size > 0 ? (int)Math.Min(99, got * 100 / size) : 0;
                    if (pct != last) { last = pct; Set("downloading", null, latest, notes, pct); }
                }
            }
            // kept open without write sharing from the check until it runs, so nothing can change it in between
            using (var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read)) using (var h = SHA256.Create())
            {
                if (!string.Equals(BitConverter.ToString(h.ComputeHash(f)).Replace("-", ""), sha, StringComparison.OrdinalIgnoreCase)) throw new Exception("checksum mismatch");
                Set("installing", null, latest, notes, 100);
                Log.Write("running the Setup of " + latest);
                Run(file, "/SILENT /SP- /NORESTART /LANG=" + App.Lang);
            }
            return true;
        }
        catch (Exception e) { Set("error", e.Message, latest, notes); Log.Write("update: " + e.Message); return false; }
        finally { busy = 0; }
    }

    // changed by the tests only
    public Action<string, string> Run = (file, args) => { using (Process.Start(new ProcessStartInfo(file, args) { UseShellExecute = true })) { } };

    // built here from the project name and the checked version, never taken from the answer
    public string Page()
    {
        return Js.Str(status, "latest") != null && Js.Str(status, "state") != "ok" ? Site + repo + "/releases/tag/v" + Js.Str(status, "latest") : null;
    }

    public void OpenPage()
    {
        string p = Page();
        if (p != null) Safe.ShellOpen(p);
    }
}