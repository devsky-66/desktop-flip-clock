using System;
using System.Diagnostics;
using System.Text;
using System.Runtime.InteropServices;
class P {
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern IntPtr FindWindow(string c, string t);
  [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int hh, uint f);
  [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int c);
  [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
  [StructLayout(LayoutKind.Sequential)] struct RECT { public int L,T,R,B; }
  static void Dump(string tag) {
    IntPtr h = FindWindow(null, "FlipClock翻页时钟");
    RECT r; GetWindowRect(h, out r);
    var sb = new StringBuilder(256); GetWindowText(h, sb, 256);
    Console.WriteLine(tag + " hwnd=" + h + " title='" + sb + "' rect=" + r.L + "," + r.T + "-" + r.R + "," + r.B
      + " style=0x" + GetWindowLong(h, -16).ToString("X8") + " ex=0x" + GetWindowLong(h, -20).ToString("X8"));
  }
  static void Main() {
    StartProcess(@"E:\Code\桌面时钟\dist\FlipClock.exe");
    Stopwatch sw = Stopwatch.StartNew();
    while (sw.ElapsedMilliseconds < 15000) {
      IntPtr h = FindWindow(null, "FlipClock翻页时钟");
      if (h != IntPtr.Zero) break;
      System.Threading.Thread.Sleep(50);
    }
    Dump("t0  ");
    for (int i = 1; i <= 6; i++) {
      System.Threading.Thread.Sleep(1000);
      Dump("t" + i + "s ");
    }
    Console.WriteLine("-- move to 490,330 --");
    IntPtr hw = FindWindow(null, "FlipClock翻页时钟");
    Console.WriteLine("SetWindowPos=" + SetWindowPos(hw, IntPtr.Zero, 490, 330, 0, 0, 0x0015));
    System.Threading.Thread.Sleep(1500);
    Dump("after move ");
  }
  static void StartProcess(string path) { Process.Start(path); }
}
