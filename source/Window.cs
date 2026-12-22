// S50 Gaming Center - the main window: WebView2 page over a Windows 11 acrylic (glass) backdrop.
// The form is black and its frame is extended over the whole client area, so DWM paints the blurred
// desktop behind it; the WebView2 background is transparent and the page draws translucent panels.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

class MainWindow : Form
{
    [StructLayout(LayoutKind.Sequential)] struct MARGINS { public int l, r, t, b; }
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);
    [DllImport("dwmapi.dll")] static extern int DwmExtendFrameIntoClientArea(IntPtr h, ref MARGINS m);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);

    static MainWindow current;
    readonly WebView2 web;
    bool ready;

    const string BrowserArgs =
        "--disable-background-networking --disable-component-update --disable-sync --disable-domain-reliability " +
        "--disable-breakpad --disk-cache-size=1 --disable-features=Translate,msEdgeSidebarV2,msEdgeShopping,AutofillServerCommunication,OptimizationHints";

    static string wanted;       // page to open once the interface is ready

    // ".invalid" can never be a real website (RFC 2606)
    const string Host = "s50.invalid";
    public static bool Ours(string uri) { Uri u; return Uri.TryCreate(uri, UriKind.Absolute, out u) && u.Scheme == "https" && u.Host == Host && u.IsDefaultPort; }

    static void GoWanted()
    {
        if (wanted == null || current == null || !current.ready) return;
        current.Send(new Dictionary<string, object> { { "type", "go" }, { "page", wanted } });
        wanted = null;
    }

    public static void ShowOrActivate(string page)
    {
        wanted = page;
        if (current != null && !current.IsDisposed)
        {
            if (current.WindowState == FormWindowState.Minimized) current.WindowState = FormWindowState.Normal;
            current.Show(); current.Activate(); SetForegroundWindow(current.Handle);
            GoWanted();
            return;
        }
        string problem = Safe.BrowserProblem();
        if (problem != null)
        {
            Log.Write("window not opened: " + problem);
            MessageBox.Show(App.Tr("ما فتحت النافذة، لأن إعداد WebView2 هذا مو آمن أو ناقص:\n", "The window was not opened, because this WebView2 setting is unsafe or missing:\n") + problem, App.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        current = new MainWindow();
        current.FormClosed += (s, e) => { current = null; };
        current.Show(); current.Activate(); SetForegroundWindow(current.Handle);
    }

    public static void CloseIfOpen() { if (current != null && !current.IsDisposed) current.Close(); }

    public static void Push()
    {
        if (current == null || !current.ready || current.WindowState == FormWindowState.Minimized) return;
        current.Send(new Dictionary<string, object> { { "type", "state" }, { "data", App.State() } });
    }

    public static void PushConfig()
    {
        if (current == null || !current.ready) return;
        current.Send(new Dictionary<string, object> { { "type", "config" }, { "config", App.ConfigForUi() } });
    }

    void Send(object o)
    {
        try { web.CoreWebView2.PostWebMessageAsJson(App.Json.Serialize(o)); } catch { }
    }

    MainWindow()
    {
        Text = App.Name;
        Icon = App.AppIcon;
        BackColor = Color.Black;
        StartPosition = FormStartPosition.Manual;
        var area = Screen.FromPoint(Cursor.Position).WorkingArea;
        float scale = DeviceDpi / 96f;
        int w = (int)Math.Min(1280 * scale, area.Width * 0.92), h = (int)Math.Min(860 * scale, area.Height * 0.92);
        Bounds = new Rectangle(area.Left + (area.Width - w) / 2, area.Top + (area.Height - h) / 2, w, h);
        MinimumSize = new Size((int)Math.Min(980 * scale, area.Width * 0.8), (int)Math.Min(640 * scale, area.Height * 0.8));

        web = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.Transparent, AllowExternalDrop = false };
        web.CreationProperties = new CoreWebView2CreationProperties { UserDataFolder = App.DataDir, AdditionalBrowserArguments = BrowserArgs };
        web.CoreWebView2InitializationCompleted += (s, e) =>
        {
            if (!e.IsSuccess)
            {
                MessageBox.Show(this, "WebView2: " + e.InitializationException.Message, App.Name, MessageBoxButtons.OK, MessageBoxIcon.Error);
                Close();
                return;
            }
            var cw = web.CoreWebView2;
            var st = cw.Settings;
            st.AreDevToolsEnabled = !Log.IsAdmin && Environment.GetEnvironmentVariable("S50_DEVTOOLS") == "1";
            st.AreHostObjectsAllowed = false;
            st.IsStatusBarEnabled = false;
            st.IsZoomControlEnabled = false;
            st.IsPasswordAutosaveEnabled = false;
            st.IsGeneralAutofillEnabled = false;
            st.AreDefaultContextMenusEnabled = st.AreDevToolsEnabled;
            st.AreBrowserAcceleratorKeysEnabled = st.AreDevToolsEnabled;
            cw.SetVirtualHostNameToFolderMapping(Host, Path.Combine(App.AppDir, "ui"), CoreWebView2HostResourceAccessKind.Deny);
            // only the page that ships with S50, and only that page may give commands
            cw.NavigationStarting += (a, b) => { if (!Ours(b.Uri)) b.Cancel = true; };
            cw.FrameNavigationStarting += (a, b) => { b.Cancel = true; };
            cw.PermissionRequested += (a, b) => { b.State = CoreWebView2PermissionState.Deny; };
            cw.DownloadStarting += (a, b) => { b.Cancel = true; };
            cw.NewWindowRequested += (a, b) => { b.Handled = true; };
            cw.WebMessageReceived += (a, b) =>
            {
                if (!Ours(b.Source)) return;
                try { App.HandleMessage(b.TryGetWebMessageAsString(), o => Send(o)); } catch { }
            };
            cw.NavigationCompleted += (a, b) => { ready = true; PushConfig(); Push(); GoWanted(); };
            cw.Navigate("https://" + Host + "/index.html");
        };
        Controls.Add(web);
        web.EnsureCoreWebView2Async(null);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int on = 1, acrylic = 3, round = 2;
        DwmSetWindowAttribute(Handle, 20, ref on, 4);        // DWMWA_USE_IMMERSIVE_DARK_MODE
        DwmSetWindowAttribute(Handle, 38, ref acrylic, 4);   // DWMWA_SYSTEMBACKDROP_TYPE = acrylic (Win11 22H2+)
        DwmSetWindowAttribute(Handle, 33, ref round, 4);     // DWMWA_WINDOW_CORNER_PREFERENCE = round
        var m = new MARGINS { l = -1, r = -1, t = -1, b = -1 };
        DwmExtendFrameIntoClientArea(Handle, ref m);         // the whole window becomes "glass"
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        base.OnFormClosed(e);
        web.Dispose();
    }
}
