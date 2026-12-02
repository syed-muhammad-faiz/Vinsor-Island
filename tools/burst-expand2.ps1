param([string]$prefix = "pp", [int]$count = 26, [int]$delayMs = 25)
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class NIn {
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);
}
"@
$root = "C:\Users\MUL\Desktop\Dynamic Island windows"
$x0 = 520; $y0 = 0; $w = 560; $h = 440
function Grab([string]$name) {
    $bmp = New-Object System.Drawing.Bitmap $w, $h
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($x0, $y0, 0, 0, (New-Object System.Drawing.Size $w, $h))
    $bmp.Save((Join-Path $root $name), [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $bmp.Dispose()
}
[NIn]::SetCursorPos(800, 29) | Out-Null
Start-Sleep -Milliseconds 400
Grab "$($prefix)_0.png"
[NIn]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero)
Start-Sleep -Milliseconds 25
[NIn]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero)
for ($i = 1; $i -le $count; $i++) {
    Grab ("{0}_{1:D2}.png" -f $prefix, $i)
    Start-Sleep -Milliseconds $delayMs
}
Start-Sleep -Milliseconds 700
Grab "$($prefix)_final.png"
[NIn]::SetCursorPos(1500, 800) | Out-Null
