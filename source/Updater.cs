// S50 Gaming Center - looks for a newer version in the GitHub releases of the project named in app\update.json.
// It only tells: the button opens the release page in the browser, and the user downloads and installs it.
// The app does not replace its own files. 0.0.1 did, and antivirus behaviour protection (rightly) distrusts that.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;

[assembly: AssemblyTitle("S50 Gaming Center")]
[assembly: AssemblyProduct("S50 Gaming Center")]
[assembly: AssemblyVersion(App.Version)]
[assembly: AssemblyFileVersion(App.Version)]

class Updater
{
    // changed by the tests only
    public string Api = "https://api.github.com/repos/", Site = "https://github.com/";

    readonly string repo, current;
    volatile Dictionary<string, object> status;
    int busy;

    public Updater(string appRoot, string version)
    {
        current = version;
        repo = Js.Str(Js.Load(Path.Combine(appRoot, "app", "update.json")), "repo") ?? "";
        if (!Regex.IsMatch(repo, @"^[A-Za-z0-9-]+/[A-Za-z0-9._-]+$")) repo = "";
        Set(repo == "" ? "off" : "idle", null, null, null);
    }

    public Dictionary<string, object> Status() { return status; }

    // state: off | idle | none (no release yet) | ok | newer | error
    void Set(string state, string error, string latest, string notes)
    {
        status = new Dictionary<string, object> { { "state", state }, { "latest", latest }, { "error", error }, { "notes", notes } };
    }

    public void Check()
    {
        if (repo == "" || Interlocked.Exchange(ref busy, 1) == 1) return;
        try
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var rq = (HttpWebRequest)WebRequest.Create(Api + repo + "/releases/latest");
            rq.UserAgent = "S50-Gaming-Center"; rq.Accept = "application/vnd.github+json"; rq.Timeout = 15000; rq.ReadWriteTimeout = 30000;
            string body;
            using (var rs = rq.GetResponse()) using (var s = new StreamReader(rs.GetResponseStream())) body = s.ReadToEnd();
            var d = App.Json.Deserialize<Dictionary<string, object>>(body);
            Version v;
            string tag = (Js.Str(d, "tag_name") ?? "").TrimStart('v', 'V');
            if (!Regex.IsMatch(tag, @"^\d+\.\d+\.\d+$") || !Version.TryParse(tag, out v)) throw new Exception("release tag is not a version");
            if (v <= Version.Parse(current)) { Set("ok", null, tag, null); return; }
            string notes = Js.Str(d, "body") ?? "";
            Set("newer", null, tag, notes.Length > 600 ? notes.Substring(0, 600) + "…" : notes);
        }
        catch (WebException e)
        {
            var r = e.Response as HttpWebResponse;
            if (r != null && r.StatusCode == HttpStatusCode.NotFound) Set("none", null, null, null);
            else { Set("error", e.Message, null, null); Log.Write("update check: " + e.Message); }
        }
        catch (Exception e) { Set("error", e.Message, null, null); Log.Write("update check: " + e.Message); }
        finally { busy = 0; }
    }

    // built here from the project name and the checked version, never taken from the answer
    public string Page()
    {
        return Js.Str(status, "state") == "newer" ? Site + repo + "/releases/tag/v" + Js.Str(status, "latest") : null;
    }

    public void OpenPage()
    {
        string p = Page();
        if (p != null) Process.Start(new ProcessStartInfo("explorer.exe", "\"" + p + "\"") { UseShellExecute = false });
    }
}