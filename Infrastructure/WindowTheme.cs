using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace OpcTagExplorer.Infrastructure;

internal static class WindowTheme
{
    public static void Apply(Window window)
    {
        var enabled = 1;
        DwmSetWindowAttribute(new WindowInteropHelper(window).Handle, 20, ref enabled, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint hwnd, int attribute, ref int value, int size);
}
