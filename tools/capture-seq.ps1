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

            int minX = W, minY = H, maxX = -1, maxY = -1;
            int dMinX = W, dMinY = H, dMaxX = -1, dMaxY = -1;
            int dark = 0, nonWhite = 0;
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
                    int b = bytes[i], g2 = bytes[i + 1], r = bytes[i + 2];
                    int lum = (r * 38 + g2 * 75 + b * 15) >> 7;
                    bool isDark = lum < 200;
                    bool isNonWhite = lum < 250;
                    if (isNonWhite)
                    {
                        nonWhite++;
                        if (x < minX) minX = x;
                        if (y < minY) minY = y;
                        if (x > maxX) maxX = x;
                        if (y > maxY) maxY = y;
                    }
                    if (isDark)
                    {
                        dark++;
                        if (x < dMinX) dMinX = x;
                        if (y < dMinY) dMinY = y;
                        if (x > dMaxX) dMaxX = x;
                        if (y > dMaxY) dMaxY = y;
                    }
                }
            }
            bmp.Save(path, ImageFormat.Png);
            string halo = minX == W ? "halo:none" : "halo:" + minX + "," + minY + "," + maxX + "," + maxY;
            string shell = dMinX == W ? "dark:none" : "dark:" + dMinX + "," + dMinY + "," + dMaxX + "," + dMaxY;
            return halo + " nw:" + nonWhite + " " + shell + " dk:" + dark;
        }
    }
}
"@
Add-Type -TypeDefinition $code -ReferencedAssemblies System.Drawing

Get-Process VinsorIsland -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 400

$bd = Start-Process powershell -WindowStyle Hidden -ArgumentList @(
    '-NoProfile','-ExecutionPolicy','Bypass','-File',
    "`"$root\tools\backdrop-white.ps1`"") -PassThru
Start-Sleep -Milliseconds 1200

$app = Start-Process $exe -PassThru
[SeqCap]::SetCursorPos(1500, 800) | Out-Null
Start-Sleep -Milliseconds 1600
"sf  " + [SeqCap]::Grab("$root\seq_sf.png")

[SeqCap]::SetCursorPos(800, 29) | Out-Null
for ($i = 0; $i -lt 16; $i++) {
    $tag = "{0:D2}" -f $i
    "hv_$tag " + [SeqCap]::Grab("$root\seq_hv_$tag.png")
    Start-Sleep -Milliseconds 30
}
Start-Sleep -Milliseconds 500
"hf  " + [SeqCap]::Grab("$root\seq_hf.png")

[SeqCap]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero)
[SeqCap]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero)
for ($i = 0; $i -lt 22; $i++) {
    $tag = "{0:D2}" -f $i
    "ex_$tag " + [SeqCap]::Grab("$root\seq_ex_$tag.png")
    Start-Sleep -Milliseconds 30
}
Start-Sleep -Milliseconds 600
"ef  " + [SeqCap]::Grab("$root\seq_ef.png")

[SeqCap]::SetCursorPos(1500, 800) | Out-Null
Start-Sleep -Milliseconds 900
"out " + [SeqCap]::Grab("$root\seq_out.png")

Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue
Stop-Process -Id $bd.Id -Force -ErrorAction SilentlyContinue
