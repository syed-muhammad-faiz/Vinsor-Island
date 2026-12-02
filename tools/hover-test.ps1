param([string]$exe = "C:\Users\MUL\Desktop\Dynamic Island windows\src\VinsorIsland.App\bin\Release\net8.0-windows10.0.19041.0\VinsorIsland.exe")
$root = "C:\Users\MUL\Desktop\Dynamic Island windows"
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
$code = @"
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

public static class SeqCap
{
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);

    private const int X0 = 300, Y0 = 0, W = 1000, H = 440;

    public static string Grab(string path)
    {
        using (var bmp = new Bitmap(W, H, PixelFormat.Format32bppArgb))
        {
            using (var g = Graphics.FromImage(bmp))
                g.CopyFromScreen(X0, Y0, 0, 0, new Size(W, H));
            int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1, nw = 0;
            var data = bmp.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            var bytes = new byte[data.Stride * H];
            Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
            bmp.UnlockBits(data);
            for (int y = 0; y < H; y++)
            {
                int row = y * data.Stride;
                for (int x = 0; x < W; x++)
                {
                    int i = row + x * 4;
                    int lum = (bytes[i + 2] * 38 + bytes[i + 1] * 75 + bytes[i] * 15) >> 7;
                    if (lum < 250)
                    {
                        nw++;
                        if (x < minX) minX = x;
                        if (y < minY) minY = y;
                        if (x > maxX) maxX = x;
                        if (y > maxY) maxY = y;
                    }
                }
            }
            bmp.Save(path, ImageFormat.Png);
            return nw == 0 ? "none" : minX + "," + minY + "," + maxX + "," + maxY + " nw:" + nw;
        }
    }
}
"@
Add-Type -TypeDefinition $code -ReferencedAssemblies System.Drawing

Get-Process VinsorIsland -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 500

$bd = Start-Process powershell -WindowStyle Hidden -ArgumentList @(
    '-NoProfile','-ExecutionPolicy','Bypass','-File',
    "`"$root\tools\backdrop-white.ps1`"") -PassThru
Start-Sleep -Milliseconds 1200

$app = Start-Process $exe -PassThru
[SeqCap]::SetCursorPos(1500, 800) | Out-Null
Start-Sleep -Milliseconds 1600
"sf  " + [SeqCap]::Grab("$root\ht_sf.png")

[SeqCap]::SetCursorPos(800, 29) | Out-Null
$sw = [System.Diagnostics.Stopwatch]::StartNew()
for ($i = 0; $i -lt 24; $i++) {
    $tag = "{0:D2}" -f $i
    "hv_$tag t=$($sw.ElapsedMilliseconds)ms " + [SeqCap]::Grab("$root\ht_hv_$tag.png")
    Start-Sleep -Milliseconds 50
}
Start-Sleep -Milliseconds 3000
"late t=$($sw.ElapsedMilliseconds)ms " + [SeqCap]::Grab("$root\ht_late.png")
$alive = Get-Process -Id $app.Id -ErrorAction SilentlyContinue
"alive: " + ($alive -ne $null)

Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue
Stop-Process -Id $bd.Id -Force -ErrorAction SilentlyContinue
