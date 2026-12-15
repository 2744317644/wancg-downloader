using System.Runtime.InteropServices;

namespace WnacgDownloader;

/// <summary>
/// Enforces a minimum Win32 window size. AppWindow.Changed is not reliably
/// raised for user resizes in the unpackaged WinUI 3 app, so enforce it at
/// WM_GETMINMAXINFO instead; otherwise the NavigationView plus cards can be
/// clipped at small sizes.
/// </summary>
internal static class WindowSizing
{
    private const int WmGetMinMaxInfo = 0x0024;
    private const int WmWindowPosChanging = 0x0046;
    private const uint SwpNoSize = 0x0001;
    private const uint SubclassId = 1;
    private const int DefaultMinWidthDips = 1100;
    private const int DefaultMinHeightDips = 700;
    private static readonly Dictionary<IntPtr, (int Width, int Height)> MinSizes = new();

    private delegate IntPtr SubclassProc(
        IntPtr hWnd,
        uint msg,
        IntPtr wParam,
        IntPtr lParam,
        UIntPtr uIdSubclass,
        UIntPtr dwRefData
    );

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MinMaxInfo
    {
        public Point Reserved;
        public Point MaxSize;
        public Point MaxPosition;
        public Point MinTrackSize;
        public Point MaxTrackSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowPos
    {
        public IntPtr Hwnd;
        public IntPtr HwndInsertAfter;
        public int X;
        public int Y;
        public int Cx;
        public int Cy;
        public uint Flags;
    }

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    [DllImport("comctl32.dll", SetLastError = true)]
    private static extern bool SetWindowSubclass(
        IntPtr hWnd,
        SubclassProc pfnSubclass,
        UIntPtr uIdSubclass,
        UIntPtr dwRefData
    );

    [DllImport("comctl32.dll")]
    private static extern IntPtr DefSubclassProc(
        IntPtr hWnd,
        uint msg,
        IntPtr wParam,
        IntPtr lParam
    );

    private static SubclassProc? _proc;

    public static void Apply(IntPtr hwnd, int minWidthDips = DefaultMinWidthDips, int minHeightDips = DefaultMinHeightDips)
    {
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        MinSizes[hwnd] = (minWidthDips, minHeightDips);
        _proc = WndProc;
        SetWindowSubclass(hwnd, _proc, (UIntPtr)SubclassId, UIntPtr.Zero);
    }

    private static (int Width, int Height) DipsFor(IntPtr hwnd) =>
        MinSizes.TryGetValue(hwnd, out var dips)
            ? dips
            : (DefaultMinWidthDips, DefaultMinHeightDips);

    private static int MinWidth(IntPtr hwnd) => ScaleForDpi(hwnd, DipsFor(hwnd).Width);

    private static int MinHeight(IntPtr hwnd) => ScaleForDpi(hwnd, DipsFor(hwnd).Height);

    public static int MinWidthPixels(IntPtr hwnd) => MinWidth(hwnd);

    public static int MinHeightPixels(IntPtr hwnd) => MinHeight(hwnd);

    public static double DpiScale(IntPtr hwnd)
    {
        var dpi = GetDpiForWindow(hwnd);
        return dpi == 0 ? 1.0 : dpi / 96.0;
    }

    private static int ScaleForDpi(IntPtr hwnd, int dips)
    {
        var dpi = GetDpiForWindow(hwnd);
        if (dpi == 0)
        {
            dpi = 96;
        }

        return (int)Math.Ceiling(dips * dpi / 96.0);
    }

    private static IntPtr WndProc(
        IntPtr hWnd,
        uint msg,
        IntPtr wParam,
        IntPtr lParam,
        UIntPtr uIdSubclass,
        UIntPtr dwRefData
    )
    {
        if (msg == WmGetMinMaxInfo)
        {
            var info = Marshal.PtrToStructure<MinMaxInfo>(lParam);
            info.MinTrackSize.X = Math.Max(info.MinTrackSize.X, MinWidth(hWnd));
            info.MinTrackSize.Y = Math.Max(info.MinTrackSize.Y, MinHeight(hWnd));
            Marshal.StructureToPtr(info, lParam, false);
        }
        else if (msg == WmWindowPosChanging)
        {
            // WM_GETMINMAXINFO only constrains interactive sizing. Clamp every
            // programmatic/snap resize too, otherwise the window can end up
            // smaller than the layout can support at non-100% display scaling.
            var pos = Marshal.PtrToStructure<WindowPos>(lParam);
            if ((pos.Flags & SwpNoSize) == 0 && pos.Cx > 0 && pos.Cy > 0)
            {
                var minWidth = MinWidth(hWnd);
                var minHeight = MinHeight(hWnd);
                if (pos.Cx < minWidth)
                {
                    pos.Cx = minWidth;
                }

                if (pos.Cy < minHeight)
                {
                    pos.Cy = minHeight;
                }

                Marshal.StructureToPtr(pos, lParam, false);
            }
        }

        return DefSubclassProc(hWnd, msg, wParam, lParam);
    }
}
