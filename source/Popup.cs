// S50 Gaming Center - the app's own notification: a small window in the corner of the screen.
// Not a Windows toast, because those disappear without a trace when notifications are turned off in Windows.
// It never takes the focus. Ordinary notices wait until the game is closed; urgent ones show at once.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

class Popup : Form
{
    class Item { public string Title, Text, Page; public bool Critical; }
    static readonly Queue<Item> waiting = new Queue<Item>();
    static Popup open;

    readonly Item item;
    readonly Timer timer = new Timer { Interval = 100 };
    readonly float k;
    int left;

    // UI thread only
    public static void Add(string title, string text, string page, bool critical)
    {
        var i = new Item { Title = title, Text = text, Page = page, Critical = critical };
        if (critical && open != null && !open.item.Critical) { waiting.Enqueue(open.item); open.Close(); }
        if (critical && open == null) { Open(i); return; }
        if (waiting.Count < 10) waiting.Enqueue(i);
        Next();
    }

    // called once a second by the tray host
    public static void Next()
    {
        if (open != null || waiting.Count == 0) return;
        if (Gaming.Playing && !waiting.Peek().Critical) return;
        Open(waiting.Dequeue());
    }

    static void Open(Item i) { open = new Popup(i); open.Show(); }

    Popup(Item i)
    {
        item = i;
        k = DeviceDpi / 96f;
        left = i.Critical ? 150 : 90;          // tenths of a second
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual;
        BackColor = Color.FromArgb(22, 25, 31); DoubleBuffered = true; Cursor = Cursors.Hand; Opacity = 0.97;
        int w = (int)(350 * k), lines = i.Text.Split('\n').Length;
        using (var g = CreateGraphics()) using (var f = TextFont())
        {
            var s = g.MeasureString(i.Text, f, w - (int)(74 * k));
            Size = new Size(w, (int)(Math.Max(s.Height, lines * f.GetHeight(g)) + 58 * k));
        }
        var a = Screen.PrimaryScreen.WorkingArea;
        Location = new Point(a.Right - w - (int)(14 * k), a.Bottom - Height - (int)(14 * k));
        timer.Tick += (s, e) => { if (Bounds.Contains(MousePosition)) return; if (--left <= 0) Close(); };
        timer.Start();
        MouseClick += (s, e) => { string p = item.Page; Close(); if (e.Button == MouseButtons.Left) MainWindow.ShowOrActivate(p); };
    }

    Font TextFont() { return new Font("Segoe UI", 12.5f * k, GraphicsUnit.Pixel); }
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams
    {
        get { var c = base.CreateParams; c.ExStyle |= 0x08000000 | 0x80 | 0x8; return c; }     // no activate, tool window, topmost (the TopMost property would take the focus)
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit; g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        bool rtl = App.Lang == "ar";
        var col = item.Critical ? Color.FromArgb(255, 77, 85) : Color.FromArgb(200, 16, 46);
        using (var p = new Pen(Color.FromArgb(60, 65, 74))) g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
        int bar = (int)(4 * k), ic = (int)(32 * k), pad = (int)(14 * k);
        using (var b = new SolidBrush(col)) g.FillRectangle(b, rtl ? Width - bar : 0, 0, bar, Height);
        using (var icon = new Icon(App.AppIcon, ic, ic)) g.DrawIcon(icon, new Rectangle(rtl ? Width - pad - bar - ic : pad + bar, pad, ic, ic));
        int x0 = rtl ? pad : pad * 2 + bar + ic, tw = Width - ic - pad * 3 - bar;
        using (var sf = new StringFormat { Trimming = StringTrimming.EllipsisCharacter }) using (var one = new StringFormat(StringFormatFlags.NoWrap) { Trimming = StringTrimming.EllipsisCharacter })
        using (var big = new Font("Segoe UI Semibold", 15 * k, GraphicsUnit.Pixel)) using (var f = TextFont()) using (var grey = new SolidBrush(Color.FromArgb(190, 196, 206)))
        {
            if (rtl) { sf.FormatFlags |= StringFormatFlags.DirectionRightToLeft; one.FormatFlags |= StringFormatFlags.DirectionRightToLeft; }
            g.DrawString(item.Title, big, Brushes.White, new RectangleF(x0, pad - 2 * k, tw, 24 * k), one);
            g.DrawString(item.Text, f, grey, new RectangleF(x0, pad + 24 * k, tw, Height - pad - 24 * k), sf);
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        timer.Dispose();
        if (open == this) open = null;
        base.OnFormClosed(e);
    }
}
