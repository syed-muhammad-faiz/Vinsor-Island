Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Windows.Forms, System.Drawing
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public class Clicker {
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint f, uint dx, uint dy, uint d, int e);
    public static void Click(int x, int y) {
        SetCursorPos(x, y);
        System.Threading.Thread.Sleep(200);
        mouse_event(2, 0, 0, 0, 0);
        System.Threading.Thread.Sleep(60);
        mouse_event(4, 0, 0, 0, 0);
    }
}
"@
$root = [System.Windows.Automation.AutomationElement]::RootElement
$win = $null
foreach ($w in $root.FindAll([System.Windows.Automation.TreeScope]::Children, [System.Windows.Automation.Condition]::TrueCondition)) {
    if ($w.Current.Name -like "*Settings*") { $win = $w; break }
}
if ($null -eq $win) { "NO WINDOW BEFORE CLICK"; exit 1 }
$cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, "Appearance")
$el = $win.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
if ($null -eq $el) { "NO TAB"; exit 1 }
$r = $el.Current.BoundingRectangle
$cx = [int]($r.Left + $r.Width / 2)
$cy = [int]($r.Top + $r.Height / 2)
"CLICKING: $cx,$cy"
[Clicker]::Click($cx, $cy)
Start-Sleep -Milliseconds 900
$still = $null
foreach ($w in $root.FindAll([System.Windows.Automation.TreeScope]::Children, [System.Windows.Automation.Condition]::TrueCondition)) {
    if ($w.Current.Name -like "*Settings*") { $still = $w; break }
}
if ($null -eq $still) { "WINDOW GONE AFTER CLICK" } else { "WINDOW STILL OPEN: " + $still.Current.BoundingRectangle }
