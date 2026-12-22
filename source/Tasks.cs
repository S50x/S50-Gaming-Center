// S50 Gaming Center - scheduled tasks so the app runs elevated without a UAC prompt every time
// (the same idea as RX16's setup-admin.ps1):
//   S50GamingCenter\Launch  - no trigger; a normal (non-admin) launch runs this and exits -> app opens elevated
//   S50GamingCenter\Startup - at sign-in, elevated, starts in the tray
// Creating/deleting needs admin, so only the elevated app touches them.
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
            var psi = new ProcessStartInfo("schtasks.exe", args) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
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

    public static void EnsureLauncher()
    {
        // recreate when missing or when the exe moved (the XML holds the path)
        if (Exists(LaunchName) && Schtasks("/Query /TN \"" + LaunchName + "\" /XML") == 0 && PathMatches(LaunchName)) return;
        Create(LaunchName, "", "--open");
    }

    public static void SetStartup(bool on)
    {
        if (on) Create(StartupName, "<LogonTrigger><UserId>" + SecurityElement.Escape(User) + "</UserId><Delay>PT5S</Delay></LogonTrigger>", "--tray");
        else if (Exists(StartupName)) Schtasks("/Delete /TN \"" + StartupName + "\" /F");
    }

    static string User { get { return WindowsIdentity.GetCurrent().Name; } }

    static bool PathMatches(string name)
    {
        try
        {
            var psi = new ProcessStartInfo("schtasks.exe", "/Query /TN \"" + name + "\" /XML") { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true };
            using (var p = Process.Start(psi))
            {
                string xml = p.StandardOutput.ReadToEnd(); p.WaitForExit(15000);
                return xml.IndexOf(SecurityElement.Escape(Application.ExecutablePath), StringComparison.OrdinalIgnoreCase) >= 0;
            }
        }
        catch { return false; }
    }

    static void Create(string name, string trigger, string args)
    {
        string exe = Application.ExecutablePath;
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
        string f = Path.Combine(Path.GetTempPath(), "s50-task-" + Guid.NewGuid().ToString("N") + ".xml");
        try
        {
            File.WriteAllText(f, xml, Encoding.Unicode);
            if (Schtasks("/Create /TN \"" + name + "\" /XML \"" + f + "\" /F") == 0) Log.Write("task created: " + name);
        }
        finally { try { File.Delete(f); } catch { } }
    }
}
