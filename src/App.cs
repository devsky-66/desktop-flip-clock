using System;
using System.Diagnostics;
using Drawing = System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace FlipClockApp
{
    // 默认配置
    static class Defaults
    {
        public const string Theme = "Midnight";
        public const string Accent = "#1E9BFF";
    }

    public static class App
    {
        public const string Title = "FlipClock翻页时钟";
        public static readonly System.Windows.Media.FontFamily DigitFont = new FontFamily("Segoe UI");
        public static readonly System.Windows.Media.FontFamily UiFont = new FontFamily("Microsoft YaHei UI");
        public static readonly FontWeight DigitWeight = FontWeights.SemiBold;

        public static Settings S;
        internal static ClockWindow Clock;
        static System.Windows.Application app;
        static System.Windows.Forms.NotifyIcon tray;
        static SettingsWindow settingsWin;
        static Mutex mutex;

        // Explorer 重启 / 开机时托盘还没就绪，图标注册会静默丢失；
        // 监听 TaskbarCreated，托盘重建后把图标重新挂上去
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Auto)]
        static extern int RegisterWindowMessage(string msg);
        static readonly int WM_TASKBARCREATED = RegisterWindowMessage("TaskbarCreated");

        static IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_TASKBARCREATED && tray != null)
            {
                tray.Visible = false;
                tray.Visible = true;
            }
            return IntPtr.Zero;
        }

        [STAThread]
        public static void Main()
        {
            bool created;
            mutex = new Mutex(true, "FlipClock.SingleInstance_v1", out created);
            if (!created)
            {
                // 已有实例：通知它退出后接管，保证最新版本生效
                InstanceGate.EnsureSoleOwner(Title);
                try { mutex.WaitOne(3000); } catch { }
            }

            app = new System.Windows.Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.DispatcherUnhandledException += (s, e) =>
            {
                try
                {
                    string dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FlipClock");
                    System.IO.Directory.CreateDirectory(dir);
                    System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "error.log"),
                        DateTime.Now.ToString("s") + "\r\n" + e.Exception + "\r\n\r\n");
                }
                catch { }
                e.Handled = true;
            };
            app.Startup += (s, e) =>
            {
                S = Store.Load();
                Clock = new ClockWindow(S);
                Clock.Show();
                var src = HwndSource.FromHwnd(new WindowInteropHelper(Clock).Handle);
                if (src != null) src.AddHook(WndProc);
                BuildTray();
                if (S.StartHidden) Clock.Hide();
            };
            app.Run();
        }

        /// 主窗口与设置共用：把设置同步到所有可见状态并落盘
        public static void SaveNow()
        {
            if (Clock == null) return;
            S.X = Clock.Left;
            S.Y = Clock.Top;
            S.HasPosition = true;
            Store.Save(S);
        }

        public static void OpenSettings()
        {
            if (settingsWin != null && settingsWin.IsVisible)
            {
                settingsWin.Activate();
                return;
            }
            settingsWin = new SettingsWindow(S, Clock);
            settingsWin.Closed += (a, b) => settingsWin = null;
            settingsWin.Show();
        }

        public static void Quit()
        {
            SaveNow();
            if (tray != null)
            {
                tray.Visible = false;
                tray.Dispose();
                tray = null;
            }
            if (Clock != null) Clock.Close();
            app.Shutdown();
        }

        static void BuildTray()
        {
            tray = new System.Windows.Forms.NotifyIcon { Text = Title, Icon = LoadIcon() };
            var cm = new ContextMenuStrip();
            var show = new ToolStripMenuItem("显示 / 隐藏");
            show.Click += (a, b) =>
            {
                if (Clock.IsVisible) Clock.Hide();
                else { Clock.Show(); Clock.Activate(); }
            };
            var top = new ToolStripMenuItem("置顶显示") { CheckOnClick = true, Checked = S.Topmost };
            top.Click += (a, b) => { S.Topmost = Clock.Topmost = top.Checked; Store.Save(S); };
            var pin = new ToolStripMenuItem("工具条常驻") { CheckOnClick = true, Checked = S.ToolbarPinned };
            pin.Click += (a, b) => { Clock.SetPinned(pin.Checked); Store.Save(S); };
            var cfg = new ToolStripMenuItem("设置…");
            cfg.Click += (a, b) => OpenSettings();
            var auto = new ToolStripMenuItem("开机自启") { CheckOnClick = true, Checked = AutoRun.IsEnabled };
            auto.Click += (a, b) => { AutoRun.Set(auto.Checked); S.AutoStart = auto.Checked; Store.Save(S); };
            var exit = new ToolStripMenuItem("退出");
            exit.Click += (a, b) => Quit();

            cm.Items.Add(show);
            cm.Items.Add(top);
            cm.Items.Add(pin);
            cm.Items.Add(cfg);
            cm.Items.Add(new ToolStripSeparator());
            cm.Items.Add(auto);
            cm.Items.Add(exit);
            tray.ContextMenuStrip = cm;
            tray.DoubleClick += (a, b) => OpenSettings();
            tray.Visible = true;
        }

        static Drawing.Icon LoadIcon()
        {
            // 1) 构建脚本用 /resource: 把 app.ico 嵌成清单资源时走这里
            try
            {
                var asm = Assembly.GetExecutingAssembly();
                foreach (var n in asm.GetManifestResourceNames())
                {
                    if (n.EndsWith(".ico", StringComparison.OrdinalIgnoreCase))
                    {
                        using (var s = asm.GetManifestResourceStream(n))
                            if (s != null) return (Drawing.Icon)new Drawing.Icon(s).Clone();
                    }
                }
            }
            catch { }
            // 2) 兜底：/win32icon: 嵌进 EXE 的图标直接提取。
            //    旧版只有这条路却没写，LoadIcon 永远落到系统默认图标，
            //    托盘里就算有图标也认不出来是翻页时钟。
            try
            {
                var exe = Assembly.GetExecutingAssembly().Location;
                if (!string.IsNullOrEmpty(exe))
                {
                    var ico = Drawing.Icon.ExtractAssociatedIcon(exe);
                    if (ico != null) return (Drawing.Icon)ico.Clone();
                }
            }
            catch { }
            return Drawing.SystemIcons.Application;
        }
    }
}
