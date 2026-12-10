// Reef Studio screensaver for Windows.
// Windows runs a screensaver as "ReefStudio.scr /s" (show), "/p <hwnd>" (the small preview in Settings) or "/c" (Settings button).
// On /s it blacks out every monitor, unpacks the page that is built into this file, and shows it full screen in
// Microsoft Edge's kiosk mode with ?saver. Any key, click or real mouse movement closes Edge and the screensaver.
// Build: npm run build:scr  (uses the C# compiler that ships with Windows, nothing to download)
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

static class ReefSaver
{
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);

    // any key or mouse button pressed since the last call (bit 0) or held now (bit 15)
    static bool AnyKey() { bool hit = false; for (int vk = 1; vk < 255; vk++) if ((GetAsyncKeyState(vk) & 0x8001) != 0) hit = true; return hit; }

    [STAThread]
    static void Main(string[] args)
    {
        string mode = args.Length > 0 ? args[0].ToLowerInvariant().Trim() : "/c";
        if (mode.StartsWith("/p")) return;                       // the preview box stays black
        if (!mode.StartsWith("/s")) { About(); return; }

        bool fresh;
        using (var once = new Mutex(true, "ReefStudioScreensaver", out fresh))
        {
            if (!fresh) return;
            Application.EnableVisualStyles();
            Run();
        }
    }

    static void About()
    {
        MessageBox.Show(
            "Reef Studio screensaver\n\nA living reef aquarium, grown fresh by code. A new tank and reef every 8 minutes.\n\n" +
            "It runs in Microsoft Edge and needs an internet connection the first time, to load three.js.\n\n" +
            "By Robert Gourley · robertcreative.com\ngithub.com/rgourley/reef-studio",
            "Reef Studio", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    static string FindEdge()
    {
        string[] dirs = {
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) };
        foreach (var d in dirs)
        {
            if (string.IsNullOrEmpty(d)) continue;
            var p = Path.Combine(d, @"Microsoft\Edge\Application\msedge.exe");
            if (File.Exists(p)) return p;
        }
        return null;
    }

    // the page is a resource of this file; write it out when it is missing or different
    static string Unpack(string dir)
    {
        Directory.CreateDirectory(dir);
        string file = Path.Combine(dir, "index.html");
        byte[] page;
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("reef.html"))
        using (var m = new MemoryStream()) { s.CopyTo(m); page = m.ToArray(); }
        bool same = File.Exists(file) && new FileInfo(file).Length == page.Length;
        if (same) { var old = File.ReadAllBytes(file); for (int i = 0; i < old.Length && same; i++) same = old[i] == page[i]; }
        if (!same) File.WriteAllBytes(file, page);
        return file;
    }

    static void Run()
    {
        // black cover on every monitor: always on top on the others, and just a backdrop behind Edge on the main one
        foreach (var sc in Screen.AllScreens)
        {
            var f = new Form { FormBorderStyle = FormBorderStyle.None, BackColor = Color.Black, StartPosition = FormStartPosition.Manual,
                               Bounds = sc.Bounds, TopMost = !sc.Primary, ShowInTaskbar = false };
            f.Show();
        }
        Cursor.Hide();

        string edge = FindEdge();
        if (edge == null) { Cursor.Show(); MessageBox.Show("Reef Studio needs Microsoft Edge, which was not found.", "Reef Studio"); return; }
        string home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ReefStudio");
        string page = Unpack(home);
        var b = Screen.PrimaryScreen.Bounds;
        string url = new Uri(page).AbsoluteUri + "?saver";
        var psi = new ProcessStartInfo(edge,
            "--kiosk \"" + url + "\" --edge-kiosk-type=fullscreen --no-first-run --no-default-browser-check --disable-features=Translate" +
            " --user-data-dir=\"" + Path.Combine(home, "edge-profile") + "\"" +
            " --window-position=" + b.X + "," + b.Y + " --window-size=" + b.Width + "," + b.Height) { UseShellExecute = false };
        Process browser = null;
        try { browser = Process.Start(psi); } catch { }

        // input watch: a key, a mouse button, or the mouse moving more than ~12 pixels ends it (after a short grace while Edge opens)
        var start = DateTime.UtcNow; Point at = Cursor.Position;
        var t = new System.Windows.Forms.Timer { Interval = 100 };
        t.Tick += (s, e) =>
        {
            if ((DateTime.UtcNow - start).TotalSeconds < 2.5) { AnyKey(); at = Cursor.Position; return; }
            Point p = Cursor.Position; int dx = p.X - at.X, dy = p.Y - at.Y;
            if (AnyKey() || dx * dx + dy * dy > 150) Quit(browser);
        };
        t.Start();
        Application.Run();
    }

    static string CommandLine(int pid)
    {
        using (var q = new System.Management.ManagementObjectSearcher("SELECT CommandLine FROM Win32_Process WHERE ProcessId=" + pid))
            foreach (System.Management.ManagementObject o in q.Get()) return (o["CommandLine"] as string) ?? "";
        return "";
    }

    static void Quit(Process browser)
    {
        // close every Edge process using the screensaver's own profile, not just the one we started (Edge hands off between processes)
        try
        {
            foreach (var e in Process.GetProcessesByName("msedge"))
            {
                try { if (CommandLine(e.Id).IndexOf(@"\ReefStudio\edge-profile", StringComparison.OrdinalIgnoreCase) >= 0) e.Kill(); } catch { }
            }
        }
        catch { }
        Cursor.Show();
        Application.Exit();
    }
}
