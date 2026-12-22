// S50 Gaming Center - keeps the elevated app away from anything a normal program can change.
//   settings, log, sessions                     %ProgramData%\S50GamingCenter, writable by administrators only
//   browser profile                             %LOCALAPPDATA%: WebView2 runs its browser with normal rights even when S50
//                                               is elevated, so the page counts as untrusted. App.HandleMessage must never
//                                               get a command that runs, writes or deletes something the page names freely.
//   tasks that start elevated without a prompt  only for a copy inside Program Files
//   Windows programs and libraries              always by full path / from System32
// Without administrator rights there is nothing to protect: the data is then in %APPDATA% and %LOCALAPPDATA%.
using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

static class Safe
{
    const string Folder = "S50GamingCenter";
    [DllImport("kernel32.dll")] static extern bool SetDefaultDllDirectories(uint flags);

    // first thing in Main
    public static void Harden()
    {
        try { SetDefaultDllDirectories(0x1000); } catch { }      // application folder + System32, never PATH or the current folder
        // The launcher has done this already. Again here, for a start without it:
        // a user's environment can point WebView2 at another browser and .NET at a profiler library
        foreach (string k in new System.Collections.ArrayList(Environment.GetEnvironmentVariables().Keys))
            if (k.StartsWith("WEBVIEW2_", StringComparison.OrdinalIgnoreCase) || k.StartsWith("COR_", StringComparison.OrdinalIgnoreCase) || k.StartsWith("COMPLUS_", StringComparison.OrdinalIgnoreCase))
                Environment.SetEnvironmentVariable(k, null);
    }

    // ------------------------------------------------------------------ where the program is
    public static bool InProgramFiles(string path)
    {
        try { return Path.GetFullPath(path).StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) + "\\", StringComparison.OrdinalIgnoreCase); }
        catch { return false; }
    }

    public static string System32(string exe) { return Path.Combine(Environment.SystemDirectory, exe); }

    // opened by the desktop shell, so it does not inherit administrator rights
    public static void ShellOpen(string what)
    {
        if (what.IndexOf('"') >= 0) return;
        Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "\"" + what + "\"") { UseShellExecute = false });
    }

    // ------------------------------------------------------------------ where the data is
    static string data;
    static readonly object gate = new object();
    static string UserData { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Folder); } }

    public static string Data
    {
        get
        {
            lock (gate)
            {
                if (data != null) return data;
                if (!Log.IsAdmin) { Directory.CreateDirectory(UserData); return data = UserData; }
                string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), Folder);
                Protect(d);
                return data = d;
            }
        }
    }

    public static string BrowserData
    {
        get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Folder, "WebView2"); }
    }

    // Any program can create folders in ProgramData, so one that was there first is only used when an administrator owns it.
    static void Protect(string dir)
    {
        var admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
        var system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
        var all = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
        var s = new DirectorySecurity();
        s.SetAccessRuleProtection(true, false);
        s.SetOwner(admins);
        s.AddAccessRule(new FileSystemAccessRule(admins, FileSystemRights.FullControl, all, PropagationFlags.None, AccessControlType.Allow));
        s.AddAccessRule(new FileSystemAccessRule(system, FileSystemRights.FullControl, all, PropagationFlags.None, AccessControlType.Allow));
        s.AddAccessRule(new FileSystemAccessRule(WindowsIdentity.GetCurrent().User, FileSystemRights.ReadAndExecute, all, PropagationFlags.None, AccessControlType.Allow));
        if (!Directory.Exists(dir)) Directory.CreateDirectory(dir, s);
        var i = new DirectoryInfo(dir);
        var owner = i.GetAccessControl(AccessControlSections.Owner).GetOwner(typeof(SecurityIdentifier));
        if ((i.Attributes & FileAttributes.ReparsePoint) != 0 || !(owner.Equals(admins) || owner.Equals(system)))
            throw new UnauthorizedAccessException(dir);
        i.SetAccessControl(s);
    }

    // Once, from the folder used up to 0.0.5. Every file is read as JSON and written again, never copied.
    public static void ImportOldData()
    {
        string to = Data, from = UserData;
        if (to == from || File.Exists(Path.Combine(to, "config.json")) || !File.Exists(Path.Combine(from, "config.json"))) return;
        foreach (var n in new[] { "energy.json", "cooling.json", "alerts.json" }) Import(from, to, n);
        Directory.CreateDirectory(Path.Combine(to, "sessions"));
        try
        {
            foreach (var f in Directory.GetFiles(Path.Combine(from, "sessions"), "*.json"))
                if (Regex.IsMatch(Path.GetFileName(f), @"^\d{8}-\d{6}\.json$")) Import(from, to, @"sessions\" + Path.GetFileName(f));
        }
        catch (DirectoryNotFoundException) { }
        Import(from, to, "config.json");
        Log.Write("settings and sessions moved to " + to);
    }

    static void Import(string from, string to, string name)
    {
        string f = Path.Combine(from, name);
        if (!File.Exists(f) || new FileInfo(f).Length > 8 * 1024 * 1024) return;
        var d = Js.Load(f);
        if (d != null) Js.Save(Path.Combine(to, name), d);
    }

    // ------------------------------------------------------------------ WebView2
    // A normal program can write these per-user settings, and they decide which browser program WebView2 starts.
    // null = fine, otherwise what is in the way.
    public static string BrowserProblem()
    {
        if (!Log.IsAdmin) return null;
        foreach (var d in new[] { new DirectoryInfo(BrowserData).Parent, new DirectoryInfo(BrowserData) })
            if (d.Exists && (d.Attributes & FileAttributes.ReparsePoint) != 0) return d.FullName;      // a link to somewhere else
        const string policy = @"Software\Policies\Microsoft\Edge\WebView2", id = @"\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}";
        using (var k = Registry.CurrentUser.OpenSubKey(policy))
            if (k != null && (k.SubKeyCount > 0 || k.ValueCount > 0)) return @"HKEY_CURRENT_USER\" + policy;
        foreach (var root in new[] { @"SOFTWARE\WOW6432Node", "SOFTWARE" })
            using (var k = Registry.LocalMachine.OpenSubKey(root + id))
            {
                string v = k == null ? null : k.GetValue("pv") as string;
                if (!string.IsNullOrEmpty(v) && v != "0.0.0.0") return null;
            }
        return "WebView2 Runtime (all users)";
    }

    // ------------------------------------------------------------------ other programs
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("advapi32.dll")] static extern bool OpenProcessToken(IntPtr p, uint access, out IntPtr token);
    [DllImport("advapi32.dll")] static extern bool GetTokenInformation(IntPtr token, int kind, out int value, int size, out int needed);

    // true also when it can not be told
    public static bool IsElevated(int pid)
    {
        IntPtr p = OpenProcess(0x1000, false, pid), t = IntPtr.Zero;
        if (p == IntPtr.Zero) return true;
        try { int v, n; return !OpenProcessToken(p, 8, out t) || !GetTokenInformation(t, 20, out v, 4, out n) || v != 0; }
        finally { if (t != IntPtr.Zero) CloseHandle(t); CloseHandle(p); }
    }

    // ------------------------------------------------------------------ web answers
    public static string ReadText(WebResponse r, int max)
    {
        using (var s = r.GetResponseStream()) using (var m = new MemoryStream())
        {
            var b = new byte[16384]; int n;
            while ((n = s.Read(b, 0, b.Length)) > 0) { m.Write(b, 0, n); if (m.Length > max) throw new Exception("the answer is too large"); }
            return Encoding.UTF8.GetString(m.ToArray());
        }
    }
}