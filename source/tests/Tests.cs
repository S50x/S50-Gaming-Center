// Security tests, run by source\test.ps1 here and on GitHub before every release. args[0] = an empty folder to work in.
using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Net; using System.Security.Cryptography; using System.Text; using System.Threading;

static class Tests
{
    static int ok, bad;
    static void T(string name, bool pass) { if (pass) ok++; else bad++; Console.WriteLine((pass ? "PASS " : "FAIL ") + name); }

    static string release, sig, ran; static bool locked;
    static readonly byte[] file = Encoding.ASCII.GetBytes("pretend setup");
    class C { public int def; public float last; public void SetSoftware(float v) { last = v; } public void SetDefault() { def++; } }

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

        // ---- updates
        string sha, other, key, wrongKey; Func<string, string, string> sign;
        using (var h = SHA256.Create()) sha = BitConverter.ToString(h.ComputeHash(file)).Replace("-", "").ToLowerInvariant();
        other = new string('a', 64);
        var rsa = new RSACng(3072); key = Convert.ToBase64String(rsa.ExportParameters(false).Modulus); wrongKey = Convert.ToBase64String(new RSACng(3072).ExportParameters(false).Modulus);
        sign = (v, x) => Convert.ToBase64String(rsa.SignData(Encoding.ASCII.GetBytes("S50 Gaming Center\n" + v + "\n" + x), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)) + "\n";
        const string B = "http://localhost:8803/";
        string url = B + "S50x/S50-Gaming-Center/releases/download/v9.0.9/S50.Gaming.Center.Setup.9.0.9.exe";
        Func<string, string, string> rel = (x, u) => "{\"tag_name\":\"v9.0.9\",\"assets\":[{\"name\":\"S50.Gaming.Center.Setup.9.0.9.exe\",\"size\":13,\"digest\":\"sha256:" + x + "\",\"browser_download_url\":\"" + u + "\"}]}";
        var l = new HttpListener(); l.Prefixes.Add(B); l.Start();
        new Thread(() => { while (true) try {
            var c = l.GetContext(); string p = c.Request.RawUrl; byte[] b = p.EndsWith("latest") ? Encoding.UTF8.GetBytes(release) : p == "/S50x/S50-Gaming-Center/main/updates/9.0.9.sig" ? (sig == null ? null : Encoding.ASCII.GetBytes(sig)) : file;
            if (b == null) c.Response.StatusCode = 404; else c.Response.OutputStream.Write(b, 0, b.Length); c.Response.Close(); } catch { if (!l.IsListening) return; } }) { IsBackground = true }.Start();
        Directory.CreateDirectory(Path.Combine(a[0], "app")); File.WriteAllText(Path.Combine(a[0], "app", "update.json"), "{\"repo\":\"S50x/S50-Gaming-Center\"}");
        Func<string, string, bool, string, Updater> go = (r, g, allowed, k) =>
        {
            release = r; sig = g; ran = null; locked = false;
            var u = new Updater(a[0], "9.0.8") { Api = B + "repos/", Site = B, Raw = B, Key = k, Allowed = allowed };
            u.Run = (f, args) => { ran = f; try { File.WriteAllText(f, "x"); } catch (IOException) { locked = true; } };
            u.Check(); return u;
        };
        Func<Updater, string> err = u => Js.Str(u.Status(), "error");
        var x1 = go(rel(sha, url), sign("9.0.9", sha), true, key);
        T("an approved update runs, from the program folder, locked", x1.Install() && ran.StartsWith(Path.Combine(a[0], "update")) && locked);
        x1 = go(rel(sha, url), null, true, key); T("not approved: refused", err(x1) == "not approved yet" && !x1.Install() && ran == null && x1.Page() == null);
        x1 = go(rel(sha, url), sign("9.0.9", sha), true, wrongKey); T("approved with another key: refused", err(x1) == "wrong signature" && !x1.Install() && ran == null);
        x1 = go(rel(sha, url), sign("9.0.7", sha), true, key); T("approval of an older version: refused", err(x1) == "wrong signature" && !x1.Install() && ran == null);
        x1 = go(rel(other, url), sign("9.0.9", sha), true, key); T("another file under an approved version: refused", err(x1) == "wrong signature" && !x1.Install() && ran == null);
        x1 = go(rel(other, url), sign("9.0.9", other), true, key); T("a file changed on the way: refused", !x1.Install() && ran == null && err(x1) == "checksum mismatch");
        x1 = go(rel(sha, B + "x.exe"), sign("9.0.9", sha), true, key); T("another address: refused", !x1.Install() && ran == null);
        x1 = go(rel(sha, url), "not base64 !!", true, key); T("a broken signature: refused", !x1.Install() && ran == null);
        x1 = go(rel(sha, url), sign("9.0.9", sha), true, ""); T("no key built in: refused", !x1.Install() && ran == null);
        x1 = go(rel(sha, url), sign("9.0.9", sha), false, key); T("outside Program Files: only the page opens", Js.Str(x1.Status(), "state") == "newer" && !x1.Install() && ran == null && x1.Page() != null);
        x1 = go(new string(' ', 3 * 1024 * 1024) + "{}", null, true, key); T("an oversized answer: refused", err(x1) == "the answer is too large");
        // an approval made by source\sign.ps1, when test.ps1 hands one over: version, sha256, signature, modulus
        if (a.Length == 5) T("an approval made by sign.ps1 is accepted", Updater.Approved(a[1], a[2], a[3], a[4]) && !Updater.Approved(a[1], other, a[3], a[4]));
        l.Stop();
        Console.WriteLine(ok + " passed, " + bad + " failed");
        return bad == 0 ? 0 : 1;
    }
}