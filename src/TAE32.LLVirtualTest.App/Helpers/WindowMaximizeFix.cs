using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;

namespace TAE32.LLVirtualTest.App.Helpers;

/// <summary>
/// WindowStyle=None + WindowChrome：
/// 1) 最大化限制在监视器工作区（不盖任务栏）
/// 2) 强制最小跟踪尺寸（拖拽不可小于 MinWidth/MinHeight）
/// 高 DPI 下若 MinTrack &gt; 工作区，Windows 会为满足最小值而盖住任务栏——必须钳到 MaxSize。
/// </summary>
public static class WindowMaximizeFix
{
    private const int WmGetMinMaxInfo = 0x0024;
    private const uint MonitorDefaultToNearest = 0x00000002;

    public static void Attach(Window window)
    {
        window.SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;
            var source = HwndSource.FromHwnd(hwnd);
            source?.AddHook((IntPtr h, int msg, IntPtr wParam, IntPtr lParam, ref bool handled) =>
                Hook(window, h, msg, wParam, lParam, ref handled));
        };
    }

    /// <summary>最大化前调用：去掉玻璃边/拖拽边，避免高 DPI 下再外扩出工作区。</summary>
    public static void PrepareChromeForMaximize(Window window)
    {
        var chrome = WindowChrome.GetWindowChrome(window);
        if (chrome is null) return;
        chrome.ResizeBorderThickness = new Thickness(0);
        chrome.GlassFrameThickness = new Thickness(0);
    }

    public static void RestoreChromeForNormal(Window window)
    {
        var chrome = WindowChrome.GetWindowChrome(window);
        if (chrome is null) return;
        chrome.ResizeBorderThickness = new Thickness(6);
        chrome.GlassFrameThickness = new Thickness(1);
    }

    private static IntPtr Hook(
        Window window, IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg != WmGetMinMaxInfo)
            return IntPtr.Zero;

        var info = Marshal.PtrToStructure<MinMaxInfo>(lParam);
        var monitor = MonitorFromWindow(hwnd, MonitorDefaultToNearest);
        if (monitor != IntPtr.Zero)
        {
            var mi = new MonitorInfo { cbSize = (uint)Marshal.SizeOf<MonitorInfo>() };
            if (GetMonitorInfo(monitor, ref mi))
            {
                var work = mi.rcWork;
                var monitorRect = mi.rcMonitor;
                info.ptMaxPosition.X = Math.Abs(work.Left - monitorRect.Left);
                info.ptMaxPosition.Y = Math.Abs(work.Top - monitorRect.Top);
                info.ptMaxSize.X = Math.Abs(work.Right - work.Left);
                info.ptMaxSize.Y = Math.Abs(work.Bottom - work.Top);
            }
        }

        // DIP → 物理像素；且绝不能大于工作区，否则 125%/150%/175% 会“挤掉”任务栏
        var dpi = VisualTreeHelper.GetDpi(window);
        var minW = (int)Math.Ceiling(window.MinWidth * dpi.DpiScaleX);
        var minH = (int)Math.Ceiling(window.MinHeight * dpi.DpiScaleY);
        if (info.ptMaxSize.X > 0)
            info.ptMinTrackSize.X = Math.Clamp(minW, 1, info.ptMaxSize.X);
        if (info.ptMaxSize.Y > 0)
            info.ptMinTrackSize.Y = Math.Clamp(minH, 1, info.ptMaxSize.Y);

        Marshal.StructureToPtr(info, lParam, true);
        handled = true;
        return IntPtr.Zero;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfo lpmi);

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MinMaxInfo
    {
        public Point ptReserved;
        public Point ptMaxSize;
        public Point ptMaxPosition;
        public Point ptMinTrackSize;
        public Point ptMaxTrackSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MonitorInfo
    {
        public uint cbSize;
        public Rect rcMonitor;
        public Rect rcWork;
        public uint dwFlags;
    }
}
