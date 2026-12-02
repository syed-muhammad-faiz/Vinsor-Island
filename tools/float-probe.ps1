param([string]$exe = "C:\Users\MUL\Desktop\Dynamic Island windows\src\VinsorIsland.App\bin\Release\net8.0-windows10.0.19041.0\VinsorIsland.exe")
$root = "C:\Users\MUL\Desktop\Dynamic Island windows"
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
$code = @"
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

public static class FloatCap
{
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);

    public static string Probe(int width, int height)
    {
        int x0 = 500, y0 = 0, w = 600, h = 90;
        using (var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb))
        {
            using (var g = Graphics.FromImage(bmp))
                g.CopyFromScreen(x0, y0, 0, 0, new Size(w, h));
            int minY = int.MaxValue, maxY = -1;
            var data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            var bytes = new byte[data.Stride * h];
            Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
            bmp.UnlockBits(data);
            for (int y = 0; y < h; y++)
            {
                int row = y * data.Stride;
                for (int x = 0; x < w; x++)
                {
                    int i = row + x * 4;
                    int lum = (bytes[i + 2] * 38 + bytes[i + 1] * 75 + bytes[i] * 15) >> 7;
                    if (lum < 180)
                    {
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
            }
            return minY == int.MaxValue ? "none" : "top:" + (y0 + minY) + " bottom:" + (y0 + maxY);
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
Start-Sleep -Milliseconds 1000

$app = Start-Process $exe -PassThru
[FloatCap]::SetCursorPos(1500, 800) | Out-Null
Start-Sleep -Milliseconds 2800

$sw = [System.Diagnostics.Stopwatch]::StartNew()
for ($i = 0; $i -lt 60; $i++) {
    "{0,4}ms {1}" -f $sw.ElapsedMilliseconds, [FloatCap]::Probe(600, 90)
    Start-Sleep -Milliseconds 55
}

Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue
Stop-Process -Id $bd.Id -Force -ErrorAction SilentlyContinue
