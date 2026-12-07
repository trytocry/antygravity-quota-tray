# Генерирует многослойную Windows-иконку app.ico (16, 32, 48, 64, 256 px) в стиле датчика квоты Antigravity
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$outIco = Join-Path $PSScriptRoot 'app.ico'
$sizes = @(16, 32, 48, 64, 256)
$pngList = New-Object System.Collections.Generic.List[byte[]]

function New-RoundedRectPath([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $d = $r * 2
    $gp = New-Object System.Drawing.Drawing2D.GraphicsPath
    $gp.AddArc($x, $y, $d, $d, 180, 90)
    $gp.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $gp.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $gp.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $gp.CloseFigure()
    return $gp
}

foreach ($sz in $sizes) {
    $bmp = New-Object System.Drawing.Bitmap($sz, $sz, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    $s = [float]$sz / 128.0

    # Фон — тёмно-синяя скруглённая плитка с градиентом
    $pad = 8.0 * $s
    $box = 112.0 * $s
    $rad = 26.0 * $s
    $rect = New-Object System.Drawing.RectangleF($pad, $pad, $box, $box)
    $path = New-RoundedRectPath $pad $pad $box $box $rad
    $bgBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        $rect,
        [System.Drawing.Color]::FromArgb(255, 24, 38, 62),
        [System.Drawing.Color]::FromArgb(255, 13, 21, 36),
        [System.Drawing.Drawing2D.LinearGradientMode]::ForwardDiagonal
    )
    $g.FillPath($bgBrush, $path)

    # Тонкая голубая обводка
    $borderPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(230, 96, 165, 250), [math]::Max(1.2, 4.5 * $s))
    $g.DrawPath($borderPen, $path)

    # Шкала датчика (фон дуги)
    $arcRect = New-Object System.Drawing.RectangleF((28.0 * $s), (30.0 * $s), (72.0 * $s), (72.0 * $s))
    $trackPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 51, 65, 85), [math]::Max(2.0, 11.0 * $s))
    $trackPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $trackPen.EndCap   = [System.Drawing.Drawing2D.LineCap]::Round
    $g.DrawArc($trackPen, $arcRect, 145, 250)

    # Активная дуга квоты (изумрудно-бирюзовая)
    $valPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 52, 211, 153), [math]::Max(2.0, 11.0 * $s))
    $valPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $valPen.EndCap   = [System.Drawing.Drawing2D.LineCap]::Round
    $g.DrawArc($valPen, $arcRect, 145, 190)

    # Стрелка и центральная точка
    $cx = 64.0 * $s; $cy = 72.0 * $s
    $nx = 86.0 * $s; $ny = 48.0 * $s
    $needlePen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 248, 250, 252), [math]::Max(1.5, 6.0 * $s))
    $needlePen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $needlePen.EndCap   = [System.Drawing.Drawing2D.LineCap]::Round
    $g.DrawLine($needlePen, $cx, $cy, $nx, $ny)

    $dotR = [math]::Max(2.0, 7.5 * $s)
    $dotBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 248, 250, 252))
    $g.FillEllipse($dotBrush, $cx - $dotR, $cy - $dotR, $dotR * 2, $dotR * 2)

    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $pngList.Add($ms.ToArray())

    $ms.Dispose(); $dotBrush.Dispose(); $needlePen.Dispose(); $valPen.Dispose(); $trackPen.Dispose()
    $borderPen.Dispose(); $bgBrush.Dispose(); $path.Dispose(); $g.Dispose(); $bmp.Dispose()
}

# Упаковываем PNG-кадры в стандартный многослойный .ico
$fs = [System.IO.File]::Open($outIco, [System.IO.FileMode]::Create)
$bw = New-Object System.IO.BinaryWriter($fs)
$bw.Write([uint16]0)                  # reserved
$bw.Write([uint16]1)                  # type = icon
$bw.Write([uint16]$sizes.Count)       # count

$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $w = if ($sizes[$i] -ge 256) { [byte]0 } else { [byte]$sizes[$i] }
    $bytes = $pngList[$i]
    $bw.Write($w)                     # width
    $bw.Write($w)                     # height
    $bw.Write([byte]0)                # color count
    $bw.Write([byte]0)                # reserved
    $bw.Write([uint16]1)              # planes
    $bw.Write([uint16]32)             # bit count
    $bw.Write([uint32]$bytes.Length)  # size
    $bw.Write([uint32]$offset)        # offset
    $offset += $bytes.Length
}
foreach ($bytes in $pngList) {
    $bw.Write($bytes)
}
$bw.Close(); $fs.Close()
Write-Output "ICON_OK: $outIco ($((Get-Item $outIco).Length) B)"
