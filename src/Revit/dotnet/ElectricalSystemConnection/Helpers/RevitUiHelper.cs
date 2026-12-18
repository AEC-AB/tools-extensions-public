using System.Runtime.InteropServices;

namespace ElectricalSystemConnection.Helpers;

public class RevitUiHelper
{
    IntPtr mainWindowHandle;

    public RevitUiHelper()
    {
        this.mainWindowHandle = System.Diagnostics.Process.GetCurrentProcess().MainWindowHandle;
    }

    internal void SetStatusText(string text)
    {
        IntPtr statusBar = FindWindowEx(
            mainWindowHandle, IntPtr.Zero,
            "msctls_statusbar32", "");

        if (statusBar != IntPtr.Zero)
        {
            SetWindowText(statusBar, text);
        }
    }

    [DllImport("user32.dll",
        SetLastError = true,
        CharSet = CharSet.Auto)]
    static extern int SetWindowText(
        IntPtr hWnd,
        string lpString);

    [DllImport("user32.dll",
        SetLastError = true)]
    static extern IntPtr FindWindowEx(
        IntPtr hwndParent,
        IntPtr hwndChildAfter,
        string lpszClass,
        string lpszWindow);
}