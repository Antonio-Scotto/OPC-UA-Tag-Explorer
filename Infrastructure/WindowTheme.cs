using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace OpcTagExplorer.Infrastructure;

internal static class WindowTheme
{
    private const int DarkMode = 20;     // DWMWA_USE_IMMERSIVE_DARK_MODE
    private const int BorderColor = 34;  // DWMWA_BORDER_COLOR (Windows 11)
    private const int CaptionColor = 35; // DWMWA_CAPTION_COLOR (Windows 11)
    private const int TextColor = 36;    // DWMWA_TEXT_COLOR (Windows 11)

    public static void Apply(Window window)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        Set(hwnd, DarkMode, 1);
        // Barra del titolo intonata alla barra superiore; su Windows 10 le chiamate falliscono senza effetti.
        Set(hwnd, CaptionColor, ColorRef(0x13, 0x1C, 0x2E));
        Set(hwnd, TextColor, ColorRef(0xE2, 0xE8, 0xF0));
        Set(hwnd, BorderColor, ColorRef(0x24, 0x30, 0x49));
    }

    private static int ColorRef(byte r, byte g, byte b) => r | (g << 8) | (b << 16);

    private static void Set(nint hwnd, int attribute, int value) =>
        DwmSetWindowAttribute(hwnd, attribute, ref value, sizeof(int));

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint hwnd, int attribute, ref int value, int size);
}
