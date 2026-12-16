using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using Microsoft.Win32;

namespace FlipClockApp
{
    [DataContract]
    public class Settings
    {
        [DataMember] public string Mode = "24H";          // 24H | 12H
        [DataMember] public bool ShowSeconds;
        [DataMember] public string Accent = "#1E9BFF";
        [DataMember(EmitDefaultValue = false)] public int? DigitColor;
        [DataMember(EmitDefaultValue = false)] public int? CardColor;
        [DataMember] public double WindowOpacity = 1.0;   // 0.2 ~ 1.0
        [DataMember] public bool Topmost = true;
        [DataMember] public bool AutoStart;
        [DataMember] public bool ToolbarPinned;           // 工具条常驻
        [DataMember] public bool Locked;                  // 锁定位置
        [DataMember] public bool StartHidden;             // 开机自启时最小化到托盘
        [DataMember] public string Theme = "Midnight";    // Midnight | Warm | Light
        [DataMember] public int AnimMs = 420;             // 0 = 不翻页直接切换
        [DataMember] public double CardW = 140, CardH = 180, CardGap = 16, CardRadius = 12, DigitSize = 112;
        [DataMember] public double Scale = 1.0;
        [DataMember] public bool HasPosition;
        [DataMember] public double X = double.NaN, Y = double.NaN;
    }

    // 读 / 写 %AppData%\FlipClock\settings.json
    public static class Store
    {
        static string FilePath
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FlipClock", "settings.json");
            }
        }

        public static Settings Load()
        {
            try
            {
                if (File.Exists(FilePath))
                    using (var fs = File.OpenRead(FilePath))
                    {
                        var s = (Settings)new DataContractJsonSerializer(typeof(Settings)).ReadObject(fs);
                        if (s != null) return s;
                    }
            }
            catch { }
            return new Settings();
        }

        public static void Save(Settings s)
        {
            try
            {
                var path = FilePath;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var tmp = path + ".tmp";
                try
                {
                    using (var fs = File.Create(tmp))
                        new DataContractJsonSerializer(typeof(Settings)).WriteObject(fs, s);
                    if (File.Exists(path)) File.Delete(path);
                    File.Move(tmp, path);
                }
                catch
                {
                    // 占用等临时故障：直接写入目标文件，保证有位置也能落盘
                    using (var fs = File.Create(path))
                        new DataContractJsonSerializer(typeof(Settings)).WriteObject(fs, s);
                }
            }
            catch { }
        }
    }

    // 单实例：直接给已有窗口发送关闭消息，再让本进程接管
    static class InstanceGate
    {
        public static void EnsureSoleOwner(string title)
        {
            try
            {
                IntPtr h = Native.FindWindow(null, title);
                if (h == IntPtr.Zero) h = Native.FindWindow(null, App.Title);
                if (h != IntPtr.Zero)
                {
                    Native.PostMessage(h, Native.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                    System.Threading.Thread.Sleep(700);
                }
            }
            catch { }
        }
    }

    static class Native
    {
        public const uint WM_CLOSE = 0x0010;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr FindWindow(string cls, string title);
        [DllImport("user32.dll")]
        public static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wp, IntPtr lp);
    }

    // 开机自启：HKCU\Software\Microsoft\Windows\CurrentVersion\Run，无需管理员权限
    static class AutoRun
    {
        const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public static bool IsEnabled
        {
            get
            {
                try
                {
                    using (var k = Registry.CurrentUser.OpenSubKey(Key))
                        return k != null && k.GetValue(App.Title) != null;
                }
                catch { return false; }
            }
        }

        public static void Set(bool on)
        {
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(Key))
                {
                    if (on)
                        k.SetValue(App.Title, "\"" + Process.GetCurrentProcess().MainModule.FileName + "\"");
                    else
                        k.DeleteValue(App.Title, false);
                }
            }
            catch { }
        }
    }
}
