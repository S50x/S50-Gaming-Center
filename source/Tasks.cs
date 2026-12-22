// S50 Gaming Center - scheduled tasks so the app runs elevated without a UAC prompt every time
// (the same idea as RX16's setup-admin.ps1):
//   S50GamingCenter\Launch  - no trigger; a normal (non-admin) launch runs this and exits -> app opens elevated
//   S50GamingCenter\Startup - at sign-in, elevated, starts in the tray
// Creating/deleting needs admin, so only the elevated app touches them.
// They start S50 elevated without asking, so they may only point into Program Files, where a normal program can not
// swap the exe. A copy anywhere else gets no task, and a task left by an older version that points elsewhere is removed.
using System;
using System.Diagnostics;
using System.IO;
using System.Security;
using System.Security.Principal;
using System.Text;
using System.Windows.Forms;

static class Tasks
{
    public const string LaunchName = @"S50GamingCenter\Launch";
    public const string StartupName = @"S50GamingCenter\Startup";

    static int Schtasks(string args)
    {
        try
        {
            var psi = new ProcessStartInfo(Safe.System32("schtasks.exe"), args) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
            using (var p = Process.Start(psi))
            {
                p.StandardOutput.ReadToEnd(); string err = p.StandardError.ReadToEnd();
                p.WaitForExit(15000);
                if (p.ExitCode != 0 && !args.StartsWith("/Query")) Log.Write("schtasks " + args.Split(' ')[0] + " failed: " + err.Trim());
                return p.ExitCode;
            }
        }
        catch (Exception e) { Log.Write("schtasks: " + e.Message); return -1; }
    }

    public static bool Exists(string name) { return Schtasks("/Query /TN \"" + name + "\"") == 0; }
    public static bool Run(string name) { return Schtasks("/Run /TN \"" + name + "\"") == 0; }

    static void Delete(string name) { if (Exists(name)) Schtasks("/Delete /TN \"" + name + "\" /F"); }

    public static void Ensure()
    {
        bool here = Safe.InProgramFiles(Application.ExecutablePath);
        string launch = Target(LaunchName), startup = Target(StartupName);
        foreach (var t in new[] { new[] { LaunchName, launch }, new[] { StartupName, startup } })
            if (t[1] != null && !Safe.InProgramFiles(t[1])) { Log.Write("task removed, it pointed to " + t[1]); Delete(t[0]); }
        if (!here) return;
        if (!Same(launch)) Create(LaunchName, "", "--open");
        if (startup != null && !Same(startup)) SetStartup(true);
    }

    static bool Same(string path) { return string.Equals(path, Application.ExecutablePath, StringComparison.OrdinalIgnoreCase); }

    public static void SetStartup(bool on)
    {
        if (on) Create(StartupName, "<LogonTrigger><UserId>" + SecurityElement.Escape(User) + "</UserId><Delay>PT5S</Delay></LogonTrigger>", "--tray");
        else Delete(StartupName);
    }

    static string User { get { return WindowsIdentity.GetCurrent().Name; } }

    // the program a task starts; null = no such task
    static string Target(string name)
    {
        try
        {
            var psi = new ProcessStartInfo(Safe.System32("schtasks.exe"), "/Query /TN \"" + name + "\" /XML") { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true };
            using (var p = Process.Start(psi))
            {
                string xml = p.StandardOutput.ReadToEnd(); p.WaitForExit(15000);
                if (p.ExitCode != 0) return null;
                var d = new System.Xml.XmlDocument { XmlResolver = null };
                d.LoadXml(xml.Substring(xml.IndexOf("<Task")));
                var c = d.GetElementsByTagName("Command");
                return c.Count == 1 ? c[0].InnerText.Trim('"') : "?";
            }
        }
        catch { return "?"; }
    }

    static void Create(string name, string trigger, string args)
    {
        string exe = Application.ExecutablePath;
        if (!Safe.InProgramFiles(exe)) { Log.Write("no task for a copy outside Program Files"); return; }
        string xml =
            "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
            "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">" +
            "<RegistrationInfo><Description>S50 Gaming Center</Description></RegistrationInfo>" +
            "<Triggers>" + trigger + "</Triggers>" +
            "<Principals><Principal id=\"Author\"><UserId>" + SecurityElement.Escape(User) + "</UserId>" +
            "<LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>" +
            "<Settings><MultipleInstancesPolicy>Parallel</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>" +
            "<StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><AllowHardTerminate>true</AllowHardTerminate><StartWhenAvailable>false</StartWhenAvailable>" +
            "<AllowStartOnDemand>true</AllowStartOnDemand><Enabled>true</Enabled><Hidden>false</Hidden>" +
            "<ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>5</Priority></Settings>" +
            "<Actions Context=\"Author\"><Exec><Command>" + SecurityElement.Escape(exe) + "</Command>" +
            "<Arguments>" + args + "</Arguments><WorkingDirectory>" + SecurityElement.Escape(Path.GetDirectoryName(exe)) + "</WorkingDirectory></Exec></Actions></Task>";
        string f = Path.Combine(Safe.Data, "s50-task-" + Guid.NewGuid().ToString("N") + ".xml");
        try
        {
            File.WriteAllText(f, xml, Encoding.Unicode);
            if (Schtasks("/Create /TN \"" + name + "\" /XML \"" + f + "\" /F") == 0) Log.Write("task created: " + name);
        }
        finally { try { File.Delete(f); } catch { } }
    }
}
