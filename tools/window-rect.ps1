param([string]$titleContains = "Settings")
Add-Type -TypeDefinition @"
using System;
using System.Text;
using System.Runtime.InteropServices;
public class WinEnum {
    public delegate bool EnumProc(IntPtr hWnd, IntPtr lParam);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr lParam);
    [DllImport("user32.dll")] public static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int count);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
    public struct RECT { public int Left, Top, Right, Bottom; }
    public static string Find(string contains) {
        string result = null;
        EnumWindows((h, l) => {
            var sb = new StringBuilder(256);
            GetWindowText(h, sb, 256);
            var t = sb.ToString();
            if (t.Contains(contains) && IsWindowVisible(h)) {
                RECT r; GetWindowRect(h, out r);
                result = r.Left + "," + r.Top + "," + r.Right + "," + r.Bottom;
                return false;
            }
            return true;
        }, IntPtr.Zero);
        return result ?? "not found";
    }
}
"@
[WinEnum]::Find($titleContains)
