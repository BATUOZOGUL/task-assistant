using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace GorevAsistani;

/// <summary>Windows 11 görünüm dokunuşları: koyu başlık çubuğu, yuvarlak köşe, Mica.</summary>
public static class Native
{
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWA_SYSTEMBACKDROP_TYPE = 38;

    private const int DWMWCP_ROUND = 2;
    private const int DWMSBT_MAINWINDOW = 2;   // Mica
    private const int DWMSBT_TRANSIENTWINDOW = 3; // Acrylic

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    [DllImport("user32.dll")]
    private static extern bool FlashWindowEx(ref FLASHWINFO pwfi);

    [StructLayout(LayoutKind.Sequential)]
    private struct FLASHWINFO
    {
        public uint cbSize;
        public IntPtr hwnd;
        public uint dwFlags;
        public uint uCount;
        public uint dwTimeout;
    }

    /// <summary>Koyu başlık + yuvarlak köşe uygular. Mica başarılıysa true döner.</summary>
    public static bool ApplyModernChrome(Window w, bool tryMica)
    {
        var hwnd = new WindowInteropHelper(w).Handle;
        if (hwnd == IntPtr.Zero) return false;

        int dark = 1;
        TrySet(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark);

        int corner = DWMWCP_ROUND;
        TrySet(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref corner);

        if (!tryMica) return false;

        int backdrop = DWMSBT_MAINWINDOW;
        return TrySet(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref backdrop);
    }

    public static void ApplyAcrylic(Window w)
    {
        var hwnd = new WindowInteropHelper(w).Handle;
        if (hwnd == IntPtr.Zero) return;
        int dark = 1;
        TrySet(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark);
        int corner = DWMWCP_ROUND;
        TrySet(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref corner);
        int backdrop = DWMSBT_TRANSIENTWINDOW;
        TrySet(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref backdrop);
    }

    private static bool TrySet(IntPtr hwnd, int attr, ref int value)
    {
        try { return DwmSetWindowAttribute(hwnd, attr, ref value, sizeof(int)) == 0; }
        catch { return false; }
    }

    [DllImport("psapi.dll")]
    private static extern bool EmptyWorkingSet(IntPtr hProcess);

    /// <summary>
    /// Pencere gizlendiğinde kullanılmayan sayfaları işletim sistemine geri verir.
    /// Uygulama gün boyu tepside durduğu için boştayken bellekte yer kaplamasın.
    /// Sayfalar gerektiğinde geri yüklenir; veri kaybı yok.
    /// </summary>
    public static void TrimMemory()
    {
        try { EmptyWorkingSet(System.Diagnostics.Process.GetCurrentProcess().Handle); }
        catch { }
    }

    /// <summary>Görev çubuğu simgesini yanıp söndürür — kullanıcı başka yerdeyse fark etsin.</summary>
    public static void Flash(Window w, uint count = 5)
    {
        try
        {
            var hwnd = new WindowInteropHelper(w).Handle;
            if (hwnd == IntPtr.Zero) return;
            var fi = new FLASHWINFO
            {
                cbSize = (uint)Marshal.SizeOf<FLASHWINFO>(),
                hwnd = hwnd,
                dwFlags = 0x00000003 | 0x0000000C, // FLASHW_ALL | FLASHW_TIMERNOFG
                uCount = count,
                dwTimeout = 0
            };
            FlashWindowEx(ref fi);
        }
        catch { }
    }
}
