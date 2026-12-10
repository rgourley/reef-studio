// Reef Studio screensaver for Windows.
// Windows runs a screensaver as "ReefStudio.scr /s" (show), "/p <hwnd>" (the small preview in Settings) or "/c" (Settings button).
// The reef page is drawn in the screensaver's own window with WebView2, the Edge engine that is part of Windows 11.
// The page and the WebView2 libraries are packed inside this file and unpacked to %LOCALAPPDATA%\ReefStudio.
// R grows a new tank, S shows CPU, GPU and frame stats; any other key, a mouse button, or moving the mouse ends it.
// Build: npm run build:scr  (C# compiler that ships with Windows; the first build downloads the WebView2 package)
// Written for the C# 5 compiler in .NET Framework 4, so no newer syntax.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

static class ReefSaver
{
    [DllImport("user32.dll")] static extern IntPtr SetParent(IntPtr child, IntPtr parent);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr hwnd, int index, int value);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hwnd, out RECT rect);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr hwnd);
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }

    const int VK_R = 0x52, VK_S = 0x53;
    static readonly string Home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ReefStudio");
    static readonly string Bin = Path.Combine(Home, "bin");
    static readonly string Page = Path.Combine(Home, "page");
    static readonly string[] Libs = { "Microsoft.Web.WebView2.Core.dll", "Microsoft.Web.WebView2.WinForms.dll", "WebView2Loader.dll" };

    // a short log of the last few runs, for when something goes wrong: %LOCALAPPDATA%\ReefStudio\log.txt
    static void Log(string m)
    {
        try
        {
            Directory.CreateDirectory(Home);
            string f = Path.Combine(Home, "log.txt");
            if (File.Exists(f) && new FileInfo(f).Length > 20000) File.Delete(f);
            File.AppendAllText(f, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + m + Environment.NewLine);
        }
        catch { }
    }

    [STAThread]
    static void Main(string[] args)
    {
        Log("start " + string.Join(" ", args));
        AppDomain.CurrentDomain.UnhandledException += (s, e) => Log("crash " + e.ExceptionObject);
        Application.ThreadException += (s, e) => Log("crash " + e.Exception);
        string mode = args.Length > 0 ? args[0].ToLowerInvariant().Trim() : "/c";
        string arg = args.Length > 1 ? args[1] : (mode.Length > 3 && mode[2] == ':' ? mode.Substring(3) : null);
        bool preview = mode.StartsWith("/p");
        if (!preview && !mode.StartsWith("/s")) { About(); return; }

        // the WebView2 libraries live in Bin; load them from there (before any method that uses them is compiled)
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
        {
            string f = Path.Combine(Bin, new AssemblyName(e.Name).Name + ".dll");
            return File.Exists(f) ? Assembly.LoadFrom(f) : null;
        };
        try { Unpack(); } catch { }
        Application.EnableVisualStyles();

        if (preview)
        {
            long h;
            if (arg != null && long.TryParse(arg, out h)) RunPreview(new IntPtr(h));
            return;
        }
        bool fresh;
        using (var once = new Mutex(true, "ReefStudioScreensaver", out fresh))
        {
            if (fresh) RunFull(); else Log("already running");
        }
    }

    static void About()
    {
        MessageBox.Show(
            "Reef Studio screensaver\n\nA living reef aquarium, grown fresh by code. A new tank and reef every 8 minutes.\n\n" +
            "While it runs: R for a new tank, S for CPU and GPU use. Any other key or the mouse ends it.\n\n" +
            "It needs an internet connection the first time, to load three.js.\n\n" +
            "By Robert Gourley · robertcreative.com\ngithub.com/rgourley/reef-studio",
            "Reef Studio", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    // write each packed file out when it is missing or different
    static void Unpack()
    {
        Directory.CreateDirectory(Bin);
        Directory.CreateDirectory(Page);
        foreach (var lib in Libs) Write(lib, Path.Combine(Bin, lib));
        Write("reef.html", Path.Combine(Page, "index.html"));
    }

    static void Write(string resource, string file)
    {
        byte[] data;
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
        using (var m = new MemoryStream()) { s.CopyTo(m); data = m.ToArray(); }
        if (File.Exists(file))
        {
            var old = File.ReadAllBytes(file);
            if (old.Length == data.Length)
            {
                bool same = true;
                for (int i = 0; i < old.Length && same; i++) same = old[i] == data[i];
                if (same) return;
            }
        }
        try { File.WriteAllBytes(file, data); } catch { }   // in use by another copy: that copy is the same version
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static WebView2 AddReef(Control host)
    {
        var wv = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.Black };
        host.Controls.Add(wv);
        Start(wv);
        return wv;
    }

    static async void Start(WebView2 wv)
    {
        try
        {
            CoreWebView2Environment.SetLoaderDllFolderPath(Bin);
            var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Home, "webview"));
            await wv.EnsureCoreWebView2Async(env);
            var c = wv.CoreWebView2;
            c.Settings.AreDefaultContextMenusEnabled = false;
            c.Settings.AreDevToolsEnabled = false;
            c.Settings.IsStatusBarEnabled = false;
            c.Settings.AreBrowserAcceleratorKeysEnabled = false;
            c.Settings.IsZoomControlEnabled = false;
            c.SetVirtualHostNameToFolderMapping("reef.studio.local", Page, CoreWebView2HostResourceAccessKind.Allow);
            c.Navigate("https://reef.studio.local/index.html?saver");
        }
        catch (Exception ex) { Log("webview " + ex.Message); }   // no WebView2 runtime: the screen just stays black
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Run(WebView2 wv, string script)
    {
        try { if (wv != null && wv.CoreWebView2 != null) wv.CoreWebView2.ExecuteScriptAsync(script); else Log("not ready for " + script); }
        catch (Exception ex) { Log("script " + ex.Message); }
    }

    // low-level keyboard and mouse hooks: they see input wherever focus is, including inside the reef's web view
    delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr mod, uint thread);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);
    [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string name);
    static HookProc keyProc, mouseProc;   // kept here so they are not garbage collected
    static volatile bool quit, wantNew, wantStats;
    static DateTime armed;
    static Point at;
    static readonly HashSet<int> down = new HashSet<int>();

    static IntPtr OnKey(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code < 0) return CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
        int msg = wParam.ToInt32(), vk = Marshal.ReadInt32(lParam);
        bool press = msg == 0x100 || msg == 0x104, release = msg == 0x101 || msg == 0x105;
        if (release) { down.Remove(vk); return (IntPtr)1; }
        if (press && down.Add(vk) && DateTime.UtcNow > armed)   // first press, not auto-repeat
        {
            if (vk == VK_R) wantNew = true;
            else if (vk == VK_S) wantStats = true;
            else { if (!quit) Log("key " + vk); quit = true; }
        }
        return (IntPtr)1;   // keys go to the screensaver only
    }

    static IntPtr OnMouse(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0 && DateTime.UtcNow > armed)
        {
            int msg = wParam.ToInt32();
            if (msg == 0x200)
            {
                int x = Marshal.ReadInt32(lParam), y = Marshal.ReadInt32(lParam, 4), dx = x - at.X, dy = y - at.Y;
                if (dx * dx + dy * dy > 150) { if (!quit) Log("mouse moved"); quit = true; }
            }
            else if (msg >= 0x201 && msg <= 0x20E) { if (!quit) Log("mouse button"); quit = true; }
        }
        else if (code >= 0 && wParam.ToInt32() == 0x200) at = new Point(Marshal.ReadInt32(lParam), Marshal.ReadInt32(lParam, 4));
        return CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void RunFull()
    {
        // a black cover on every monitor; the reef on the main one
        WebView2 reef = null;
        foreach (var sc in Screen.AllScreens)
        {
            var f = new Form { FormBorderStyle = FormBorderStyle.None, BackColor = Color.Black, StartPosition = FormStartPosition.Manual,
                               Bounds = sc.Bounds, TopMost = true, ShowInTaskbar = false, Text = "Reef Studio" };
            f.Show();
            if (sc.Primary) { reef = AddReef(f); f.Activate(); }
        }
        Cursor.Hide();

        // R: new reef. S: stats. Esc, any other key, a mouse button, or moving the mouse more than ~12 pixels ends it.
        armed = DateTime.UtcNow.AddSeconds(1.5); at = Cursor.Position;
        keyProc = OnKey; mouseProc = OnMouse;
        IntPtr mod = GetModuleHandle(null);
        SetWindowsHookEx(13, keyProc, mod, 0);     // WH_KEYBOARD_LL
        SetWindowsHookEx(14, mouseProc, mod, 0);   // WH_MOUSE_LL

        bool stats = false; Usage usage = null; var lastSent = DateTime.MinValue;
        var t = new System.Windows.Forms.Timer { Interval = 50 };
        t.Tick += (s, e) =>
        {
            if (quit) { Usage.Stop(); Cursor.Show(); Environment.Exit(0); }
            if (wantNew) { wantNew = false; Log("new reef"); Run(reef, "window.__saver&&__saver('r')"); }
            if (wantStats)
            {
                wantStats = false; stats = !stats; Log("stats " + (stats ? "on" : "off"));
                Run(reef, "window.__saver&&__saver('s')");
                if (stats && usage == null) usage = new Usage();
            }
            if (stats && (DateTime.UtcNow - lastSent).TotalSeconds >= 1)
            {
                lastSent = DateTime.UtcNow;
                int cpu = usage.Cpu, gpu = usage.Gpu;
                if (cpu >= 0) Run(reef, "window.__sys&&__sys(" + cpu + "," + (gpu < 0 ? "'?'" : gpu.ToString()) + ")");
            }
        };
        t.Start();
        Application.Run();
    }

    // CPU and GPU use, sampled once a second on a background thread. CPU from the counter Task Manager reads; GPU from
    // NVIDIA's own nvidia-smi when there is one (Windows' GPU counters read zero on some systems), else Windows' counters
    sealed class Usage
    {
        public volatile int Cpu = -1, Gpu = -1;
        static Process smi;

        public Usage()
        {
            string tool = Path.Combine(Environment.SystemDirectory, "nvidia-smi.exe");
            if (File.Exists(tool))
            {
                try
                {
                    smi = Process.Start(new ProcessStartInfo(tool, "--query-gpu=utilization.gpu --format=csv,noheader,nounits -lms 1000")
                        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true });
                    var reader = new Thread(() =>
                    {
                        try
                        {
                            string line; while ((line = smi.StandardOutput.ReadLine()) != null) { int v; if (int.TryParse(line.Trim(), out v)) Gpu = v; }
                        }
                        catch { }
                    }) { IsBackground = true };
                    reader.Start();
                }
                catch (Exception ex) { Log("nvidia-smi " + ex.Message); smi = null; }
            }
            var th = new Thread(Loop) { IsBackground = true, Priority = ThreadPriority.BelowNormal };
            th.Start();
        }

        public static void Stop() { try { if (smi != null && !smi.HasExited) smi.Kill(); } catch { } }

        void Loop()
        {
            PerformanceCounter cpu = null;
            try { cpu = new PerformanceCounter("Processor Information", "% Processor Utility", "_Total"); cpu.NextValue(); }
            catch { try { cpu = new PerformanceCounter("Processor", "% Processor Time", "_Total"); cpu.NextValue(); } catch (Exception ex) { Log("cpu " + ex.Message); cpu = null; } }
            PerformanceCounterCategory cat = null;
            if (smi == null) try { cat = new PerformanceCounterCategory("GPU Engine"); } catch (Exception ex) { Log("gpu " + ex.Message); }
            Dictionary<string, CounterSample> before = null;
            while (true)
            {
                try { Cpu = cpu != null ? (int)Math.Round(Math.Min(100, cpu.NextValue())) : 0; } catch { Cpu = 0; }
                try
                {
                    if (cat != null)
                    {
                        // every process's 3D engine use, added up per graphics card, between two readings a second apart
                        var now = new Dictionary<string, CounterSample>();
                        var data = cat.ReadCategory()["Utilization Percentage"];
                        foreach (InstanceData d in data.Values) if (d.InstanceName.EndsWith("engtype_3D")) now[d.InstanceName] = d.Sample;
                        if (before != null)
                        {
                            var byCard = new Dictionary<string, float>();
                            foreach (var kv in now)
                            {
                                CounterSample old; if (!before.TryGetValue(kv.Key, out old)) continue;
                                float v = CounterSample.Calculate(old, kv.Value);
                                string n = kv.Key; int i = n.IndexOf("_luid_"), j = n.IndexOf("_phys_");
                                string card = i >= 0 && j > i ? n.Substring(i, j - i) : "";
                                float sum; byCard.TryGetValue(card, out sum); byCard[card] = sum + v;
                            }
                            float best = 0; foreach (var v in byCard.Values) best = Math.Max(best, v);
                            Gpu = (int)Math.Round(Math.Min(100, best));
                        }
                        before = now;
                    }
                }
                catch (Exception ex) { Log("gpu " + ex.Message); cat = null; Gpu = -1; }
                Thread.Sleep(1000);
            }
        }
    }

    // the little monitor picture in Settings: our window becomes a child of the one Windows gives us
    [MethodImpl(MethodImplOptions.NoInlining)]
    static void RunPreview(IntPtr parent)
    {
        if (!IsWindow(parent)) return;
        RECT r; GetClientRect(parent, out r);
        var f = new Form { FormBorderStyle = FormBorderStyle.None, BackColor = Color.Black, ShowInTaskbar = false, StartPosition = FormStartPosition.Manual };
        IntPtr h = f.Handle;
        SetWindowLong(h, -16, 0x40000000 | 0x10000000);   // GWL_STYLE = WS_CHILD | WS_VISIBLE
        SetParent(h, parent);
        f.Location = Point.Empty;
        f.Size = new Size(r.Right - r.Left, r.Bottom - r.Top);
        f.Visible = true;
        AddReef(f);
        var t = new System.Windows.Forms.Timer { Interval = 500 };
        t.Tick += (s, e) => { if (!IsWindow(parent)) Environment.Exit(0); };
        t.Start();
        Application.Run();
    }
}
