# Generates the app icons (icon.ico = active/green, icon-idle.ico = idle/grey), on a transparent background.
# Run: powershell -ExecutionPolicy Bypass -File make-icon.ps1
param([string]$OutDir = $PSScriptRoot, [string]$PreviewPng = "")

Add-Type -AssemblyName System.Drawing
$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256

function C([string]$hex) { [System.Drawing.ColorTranslator]::FromHtml($hex) }

function Draw-Icon([int]$s, [bool]$idle) {
    # One shape, like the icons of the other apps (see DESIGN.md): a thick power symbol with a
    # diagonal gradient through neighbouring hues, top left to bottom right, on a transparent
    # background. Green while active, grey while idle (the tray shows both).
    $bmp = New-Object System.Drawing.Bitmap $s, $s
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.PixelOffsetMode = 'HighQuality'
    $g.Clear([System.Drawing.Color]::Transparent)

    $stops = if ($idle) { '#A3A9B3', '#6B7280', '#4B5563' } else { '#5BD47A', '#16A34A', '#0F7A5A' }

    # The furthest point lies 0.45 x size from the centre, the shared padding of the sibling icons.
    $c = $s / 2.0
    $w = $s * 0.19                      # stroke width
    $rr = $s * 0.355                    # ring radius (outer edge 0.45)
    $span = $s * 0.42
    $brush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.PointF(($c - $span), ($c - $span))),
        (New-Object System.Drawing.PointF(($c + $span), ($c + $span))),
        (C $stops[0]), (C $stops[2]))
    $blend = New-Object System.Drawing.Drawing2D.ColorBlend 3
    $blend.Colors = [System.Drawing.Color[]]@((C $stops[0]), (C $stops[1]), (C $stops[2]))
    $blend.Positions = [single[]]@(0, 0.5, 1)
    $brush.InterpolationColors = $blend

    $pen = New-Object System.Drawing.Pen $brush, $w
    $pen.StartCap = 'Round'; $pen.EndCap = 'Round'
    # Ring open at the top: 45 degrees either side of 12 o'clock leaves room around the bar.
    $g.DrawArc($pen, ($c - $rr), ($c - $rr), (2 * $rr), (2 * $rr), 315, 270)
    $g.DrawLine($pen, $c, ($c - $s * 0.45 + $w / 2), $c, ($c - $s * 0.02))

    $pen.Dispose(); $brush.Dispose(); $g.Dispose()
    return $bmp
}

function Write-Ico([string]$path, [bool]$idle) {
    $pngs = foreach ($s in $sizes) {
        $b = Draw-Icon $s $idle
        $ms = New-Object System.IO.MemoryStream
        $b.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png); $b.Dispose()
        ,@($s, $ms.ToArray())
    }
    $fs = [System.IO.File]::Create($path)
    $bw = New-Object System.IO.BinaryWriter $fs
    $bw.Write([UInt16]0); $bw.Write([UInt16]1); $bw.Write([UInt16]$pngs.Count)
    $offset = 6 + 16 * $pngs.Count
    foreach ($p in $pngs) {
        $dim = if ($p[0] -ge 256) { 0 } else { $p[0] }
        $bw.Write([byte]$dim); $bw.Write([byte]$dim); $bw.Write([byte]0); $bw.Write([byte]0)
        $bw.Write([UInt16]1); $bw.Write([UInt16]32)
        $bw.Write([UInt32]$p[1].Length); $bw.Write([UInt32]$offset)
        $offset += $p[1].Length
    }
    foreach ($p in $pngs) { $bw.Write([byte[]]$p[1]) }
    $bw.Close()
}

Write-Ico (Join-Path $OutDir 'icon.ico') $false
Write-Ico (Join-Path $OutDir 'icon-idle.ico') $true

if ($PreviewPng) {
    # Contact sheet of all sizes, active row on top, idle row below
    $sheet = New-Object System.Drawing.Bitmap 760, 560
    $g = [System.Drawing.Graphics]::FromImage($sheet); $g.Clear((C '#F3F4F6'))
    $x = 10
    foreach ($s in 16, 24, 32, 48, 64, 128, 256) {
        $g.DrawImage((Draw-Icon $s $false), $x, 10, $s, $s)
        $g.DrawImage((Draw-Icon $s $true), $x, 290, $s, $s)
        $x += $s + 12
    }
    $g.Dispose(); $sheet.Save($PreviewPng); $sheet.Dispose()
}
