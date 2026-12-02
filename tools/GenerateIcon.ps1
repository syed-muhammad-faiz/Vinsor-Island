# Generates the VINSOR ISLAND application icon (multi-resolution ICO + preview PNG).
Add-Type -AssemblyName System.Drawing

$root = Split-Path -Parent $PSScriptRoot
$iconDir = Join-Path $root "assets\icons"
$imgDir = Join-Path $root "assets\images"
New-Item -ItemType Directory -Force -Path $iconDir, $imgDir | Out-Null

function New-IconBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    $m = [double]$size * 0.055
    $w = [double]$size - 2 * $m
    $r = [double]$size * 0.27
    $rect = New-Object System.Drawing.RectangleF([float]$m, [float]$m, [float]$w, [float]$w)
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $path.AddArc($rect.X, $rect.Y, [float]($r * 2), [float]($r * 2), 180, 90)
    $path.AddArc($rect.Right - [float]($r * 2), $rect.Y, [float]($r * 2), [float]($r * 2), 270, 90)
    $path.AddArc($rect.Right - [float]($r * 2), $rect.Bottom - [float]($r * 2), [float]($r * 2), [float]($r * 2), 0, 90)
    $path.AddArc($rect.X, $rect.Bottom - [float]($r * 2), [float]($r * 2), [float]($r * 2), 90, 90)
    $path.CloseFigure()

    $bg = New-Object System.Drawing.Drawing2D.LinearGradientBrush($rect, [System.Drawing.Color]::FromArgb(255, 18, 19, 23), [System.Drawing.Color]::FromArgb(255, 4, 4, 6), 65.0)
    $g.FillPath($bg, $path)
    $bg.Dispose()

    $borderPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(70, 255, 255, 255), [float]([Math]::Max(1.0, $size * 0.009)))
    $g.DrawPath($borderPen, $path)
    $borderPen.Dispose()

    $glowRect = New-Object System.Drawing.RectangleF([float]$m, [float]$m, [float]$w, [float]$w)
    $glow = New-Object System.Drawing.Drawing2D.LinearGradientBrush($glowRect, [System.Drawing.Color]::FromArgb(24, 220, 224, 230), [System.Drawing.Color]::FromArgb(0, 220, 224, 230), 90.0)
    $g.FillPath($glow, $path)
    $glow.Dispose()

    $c1 = [System.Drawing.Color]::FromArgb(255, 191, 196, 204)
    $c2 = [System.Drawing.Color]::FromArgb(255, 122, 128, 137)
    $vRect = New-Object System.Drawing.RectangleF([float]($size * 0.26), [float]($size * 0.30), [float]($size * 0.48), [float]($size * 0.42))
    $vBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush($vRect, $c1, $c2, 45.0)
    $pen = New-Object System.Drawing.Pen($vBrush, [float]($size * 0.105))
    $pen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $pen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $pen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
    $g.DrawLine($pen, [float]($size * 0.315), [float]($size * 0.345), [float]($size * 0.50), [float]($size * 0.705))
    $g.DrawLine($pen, [float]($size * 0.50), [float]($size * 0.705), [float]($size * 0.685), [float]($size * 0.345))
    $pen.Dispose(); $vBrush.Dispose()

    $pillW = [float]($size * 0.24); $pillH = [float]([Math]::Max(1.5, $size * 0.035))
    $pillX = [float](($size - $pillW) / 2); $pillY = [float]($size * 0.175)
    $pillBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(210, 191, 196, 204))
    $pillPath = New-Object System.Drawing.Drawing2D.GraphicsPath
    $pillPath.AddArc($pillX, $pillY, $pillH, $pillH, 180, 180)
    $pillPath.AddArc($pillX + $pillW - $pillH, $pillY, $pillH, $pillH, 270, 180)
    $pillPath.CloseFigure()
    $g.FillPath($pillBrush, $pillPath)
    $pillBrush.Dispose(); $pillPath.Dispose()

    $path.Dispose(); $g.Dispose()
    return $bmp
}

$sizes = @(16, 20, 24, 32, 40, 48, 64, 128, 256)
$pngs = @()
foreach ($s in $sizes) {
    $bmp = New-IconBitmap $s
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $pngs += ,@($s, $ms.ToArray())
    if ($s -eq 256) { $bmp.Save((Join-Path $imgDir "vinsor-icon.png"), [System.Drawing.Imaging.ImageFormat]::Png) }
    $bmp.Dispose(); $ms.Dispose()
}

$out = New-Object System.IO.MemoryStream
$bw = New-Object System.IO.BinaryWriter($out)
$bw.Write([UInt16]0); $bw.Write([UInt16]1); $bw.Write([UInt16]$pngs.Count)
$offset = 6 + 16 * $pngs.Count
foreach ($p in $pngs) {
    $size = $p[0]; $data = $p[1]
    $bw.Write([Byte]($(if ($size -ge 256) { 0 } else { $size })))
    $bw.Write([Byte]($(if ($size -ge 256) { 0 } else { $size })))
    $bw.Write([Byte]0); $bw.Write([Byte]0)
    $bw.Write([UInt16]1); $bw.Write([UInt16]32)
    $bw.Write([UInt32]$data.Length); $bw.Write([UInt32]$offset)
    $offset += $data.Length
}
foreach ($p in $pngs) { $bw.Write($p[1]) }
[System.IO.File]::WriteAllBytes((Join-Path $iconDir "vinsor.ico"), $out.ToArray())
$bw.Dispose(); $out.Dispose()

Write-Host "Generated $iconDir\vinsor.ico ($($sizes.Count) sizes)"
