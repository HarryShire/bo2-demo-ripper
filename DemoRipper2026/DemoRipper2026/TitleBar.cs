using System;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace DemoRipper2026
{
    /// <summary>
    /// The title bar takes the sky's colour. Windows 11 lets an app colour its own caption, caption text and border
    /// (DwmSetWindowAttribute 34-36); Windows 10 ignores those, and gets a light or dark title bar (20).
    /// </summary>
    public partial class MainWindow
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20, DWMWA_BORDER_COLOR = 34,
                          DWMWA_CAPTION_COLOR = 35, DWMWA_TEXT_COLOR = 36;

        /// <summary>0xRRGGBB to Windows' 0x00BBGGRR.</summary>
        private static int Swap(int rgb) { return (rgb & 0xFF) << 16 | (rgb & 0xFF00) | (rgb >> 16) & 0xFF; }

        private void ThemeTitleBar()
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;
            try
            {
                int sky = Look.SkyAt(0), words = Look.Readable(sky, 0x0A0612, 0xFFFFFF);
                int dark = words == 0xFFFFFF ? 1 : 0, caption = Swap(sky), text = Swap(words), border = Swap(Look.Edge);
                DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, 4);
                DwmSetWindowAttribute(hwnd, DWMWA_CAPTION_COLOR, ref caption, 4);
                DwmSetWindowAttribute(hwnd, DWMWA_TEXT_COLOR, ref text, 4);
                DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, ref border, 4);
            }
            catch { }   // older Windows: the default title bar
        }
    }
}
