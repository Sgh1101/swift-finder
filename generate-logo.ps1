$ErrorActionPreference = "Stop"

$Root = Split-Path -Parent $MyInvocation.MyCommand.Path
$AssetsDir = Join-Path $Root "assets"
if (!(Test-Path $AssetsDir)) { New-Item -ItemType Directory -Force -Path $AssetsDir | Out-Null }

$Logo1024 = Join-Path $AssetsDir "swiftfinder-logo-1024.png"
$IconPath = Join-Path $Root "swiftfinder.ico"

Add-Type -AssemblyName PresentationCore
Add-Type -AssemblyName PresentationFramework
Add-Type -AssemblyName WindowsBase

function HexColor([string]$hex) { return [System.Windows.Media.ColorConverter]::ConvertFromString($hex) }

function New-SquircleGeometry([double]$inset, [double]$size) {
    $s = $size - ($inset * 2.0)
    $cx = $inset + $s * 0.5
    $cy = $inset + $s * 0.5
    $r = $s * 0.5
    $n = 4.6
    $fig = New-Object System.Windows.Media.PathFigure
    $steps = 160
    $first = $true
    for ($i = 0; $i -le $steps; $i++) {
        $theta = (2.0 * [Math]::PI * $i) / $steps
        $cosT = [Math]::Cos($theta)
        $sinT = [Math]::Sin($theta)
        $px = $cx + $r * [Math]::Sign($cosT) * [Math]::Pow([Math]::Abs($cosT), 2.0 / $n)
        $py = $cy + $r * [Math]::Sign($sinT) * [Math]::Pow([Math]::Abs($sinT), 2.0 / $n)
        $pt = New-Object System.Windows.Point $px, $py
        if ($first) { $fig.StartPoint = $pt; $first = $false }
        else { $fig.Segments.Add((New-Object System.Windows.Media.LineSegment $pt, $true)) }
    }
    $fig.IsClosed = $true
    $geom = New-Object System.Windows.Media.PathGeometry
    $geom.Figures.Add($fig)
    $geom.Freeze()
    return $geom
}

function Build-SwiftFinderLogoElement([double]$size) {
    $root = New-Object System.Windows.Controls.Canvas
    $root.Width = $size; $root.Height = $size
    $scale = $size / 1024.0
    $inner = New-Object System.Windows.Controls.Canvas
    $inner.Width = 1024; $inner.Height = 1024
    $inner.RenderTransform = New-Object System.Windows.Media.ScaleTransform $scale, $scale

    $squircleGeom = New-SquircleGeometry 68 1024
    $bgGrad = New-Object System.Windows.Media.LinearGradientBrush
    $bgGrad.StartPoint = New-Object System.Windows.Point 0.14, 0.06
    $bgGrad.EndPoint = New-Object System.Windows.Point 0.88, 0.94
    $bgGrad.GradientStops.Add((New-Object System.Windows.Media.GradientStop (HexColor "#62C8FF"), 0.0))
    $bgGrad.GradientStops.Add((New-Object System.Windows.Media.GradientStop (HexColor "#3182F6"), 0.48))
    $bgGrad.GradientStops.Add((New-Object System.Windows.Media.GradientStop (HexColor "#1657D6"), 1.0))

    $basePath = New-Object System.Windows.Shapes.Path
    $basePath.Data = $squircleGeom; $basePath.Fill = $bgGrad
    $baseShadow = New-Object System.Windows.Media.Effects.DropShadowEffect
    $baseShadow.Color = HexColor "#0C2A6E"; $baseShadow.BlurRadius = 46; $baseShadow.ShadowDepth = 18; $baseShadow.Direction = 270; $baseShadow.Opacity = 0.24
    $basePath.Effect = $baseShadow
    $inner.Children.Add($basePath) | Out-Null

    $glowGrad = New-Object System.Windows.Media.RadialGradientBrush
    $glowGrad.Center = New-Object System.Windows.Point 0.34, 0.16; $glowGrad.GradientOrigin = New-Object System.Windows.Point 0.34, 0.16
    $glowGrad.RadiusX = 0.65; $glowGrad.RadiusY = 0.58
    $glowGrad.GradientStops.Add((New-Object System.Windows.Media.GradientStop ([System.Windows.Media.Color]::FromArgb(92, 255, 255, 255)), 0.0))
    $glowGrad.GradientStops.Add((New-Object System.Windows.Media.GradientStop ([System.Windows.Media.Color]::FromArgb(16, 255, 255, 255)), 0.55))
    $glowGrad.GradientStops.Add((New-Object System.Windows.Media.GradientStop ([System.Windows.Media.Color]::FromArgb(0, 255, 255, 255)), 1.0))
    $glowPath = New-Object System.Windows.Shapes.Path
    $glowPath.Data = $squircleGeom; $glowPath.Fill = $glowGrad
    $inner.Children.Add($glowPath) | Out-Null

    $rimPath = New-Object System.Windows.Shapes.Path
    $rimPath.Data = New-SquircleGeometry 72 1024
    $rimGrad = New-Object System.Windows.Media.LinearGradientBrush
    $rimGrad.StartPoint = New-Object System.Windows.Point 0.5, 0.0; $rimGrad.EndPoint = New-Object System.Windows.Point 0.5, 1.0
    $rimGrad.GradientStops.Add((New-Object System.Windows.Media.GradientStop ([System.Windows.Media.Color]::FromArgb(135, 255, 255, 255)), 0.0))
    $rimGrad.GradientStops.Add((New-Object System.Windows.Media.GradientStop ([System.Windows.Media.Color]::FromArgb(26, 255, 255, 255)), 0.45))
    $rimGrad.GradientStops.Add((New-Object System.Windows.Media.GradientStop ([System.Windows.Media.Color]::FromArgb(55, 11, 46, 122)), 1.0))
    $rimPath.Stroke = $rimGrad; $rimPath.StrokeThickness = 6
    $inner.Children.Add($rimPath) | Out-Null

    $backGrad = New-Object System.Windows.Media.LinearGradientBrush
    $backGrad.StartPoint = New-Object System.Windows.Point 0.5, 0.0; $backGrad.EndPoint = New-Object System.Windows.Point 0.5, 1.0
    $backGrad.GradientStops.Add((New-Object System.Windows.Media.GradientStop ([System.Windows.Media.Color]::FromArgb(165, 255, 255, 255)), 0.0))
    $backGrad.GradientStops.Add((New-Object System.Windows.Media.GradientStop ([System.Windows.Media.Color]::FromArgb(105, 214, 234, 255)), 1.0))
    $backFolder = New-Object System.Windows.Shapes.Path
    $backFolder.Data = [System.Windows.Media.Geometry]::Parse("M226,330 C226,282 262,248 310,248 L438,248 C468,248 492,262 510,286 L544,328 L718,328 C766,328 798,362 798,410 L798,488 L226,488 Z")
    $backFolder.Fill = $backGrad
    $inner.Children.Add($backFolder) | Out-Null

    $sheet = New-Object System.Windows.Shapes.Rectangle
    $sheet.Width = 492; $sheet.Height = 120; $sheet.RadiusX = 26; $sheet.RadiusY = 26
    $sheet.Fill = New-Object System.Windows.Media.SolidColorBrush ([System.Windows.Media.Color]::FromArgb(190, 255, 255, 255))
    [System.Windows.Controls.Canvas]::SetLeft($sheet, 266); [System.Windows.Controls.Canvas]::SetTop($sheet, 344)
    $inner.Children.Add($sheet) | Out-Null

    $frontGrad = New-Object System.Windows.Media.LinearGradientBrush
    $frontGrad.StartPoint = New-Object System.Windows.Point 0.25, 0.0; $frontGrad.EndPoint = New-Object System.Windows.Point 0.75, 1.0
    $frontGrad.GradientStops.Add((New-Object System.Windows.Media.GradientStop (HexColor "#FFFFFF"), 0.0))
    $frontGrad.GradientStops.Add((New-Object System.Windows.Media.GradientStop (HexColor "#F4F9FF"), 0.72))
    $frontGrad.GradientStops.Add((New-Object System.Windows.Media.GradientStop (HexColor "#E2EFFF"), 1.0))
    $frontFolder = New-Object System.Windows.Shapes.Path
    $frontFolder.Data = [System.Windows.Media.Geometry]::Parse("M226,422 C226,384 256,356 294,356 L730,356 C768,356 798,384 798,422 L798,692 C798,740 760,778 712,778 L312,778 C264,778 226,740 226,692 Z")
    $frontFolder.Fill = $frontGrad
    $folderShadow = New-Object System.Windows.Media.Effects.DropShadowEffect
    $folderShadow.Color = HexColor "#0C3285"; $folderShadow.BlurRadius = 40; $folderShadow.ShadowDepth = 16; $folderShadow.Direction = 270; $folderShadow.Opacity = 0.26
    $frontFolder.Effect = $folderShadow
    $inner.Children.Add($frontFolder) | Out-Null

    $trail = New-Object System.Windows.Shapes.Path
    $trail.Data = [System.Windows.Media.Geometry]::Parse("M388,502 L476,568 L388,634")
    $trail.Stroke = New-Object System.Windows.Media.SolidColorBrush ([System.Windows.Media.Color]::FromArgb(88, 49, 130, 246))
    $trail.StrokeThickness = 36; $trail.StrokeStartLineCap = [System.Windows.Media.PenLineCap]::Round; $trail.StrokeEndLineCap = [System.Windows.Media.PenLineCap]::Round; $trail.StrokeLineJoin = [System.Windows.Media.PenLineJoin]::Round
    $inner.Children.Add($trail) | Out-Null

    $markGrad = New-Object System.Windows.Media.LinearGradientBrush
    $markGrad.StartPoint = New-Object System.Windows.Point 0.0, 0.0; $markGrad.EndPoint = New-Object System.Windows.Point 1.0, 1.0
    $markGrad.GradientStops.Add((New-Object System.Windows.Media.GradientStop (HexColor "#4AA8FF"), 0.0))
    $markGrad.GradientStops.Add((New-Object System.Windows.Media.GradientStop (HexColor "#3182F6"), 0.55))
    $markGrad.GradientStops.Add((New-Object System.Windows.Media.GradientStop (HexColor "#1B64DA"), 1.0))
    $swiftWing = New-Object System.Windows.Shapes.Path
    $swiftWing.Data = [System.Windows.Media.Geometry]::Parse("M476,474 L598,568 L476,662")
    $swiftWing.Stroke = $markGrad; $swiftWing.StrokeThickness = 48; $swiftWing.StrokeStartLineCap = [System.Windows.Media.PenLineCap]::Round; $swiftWing.StrokeEndLineCap = [System.Windows.Media.PenLineCap]::Round; $swiftWing.StrokeLineJoin = [System.Windows.Media.PenLineJoin]::Round
    $inner.Children.Add($swiftWing) | Out-Null

    $root.Children.Add($inner) | Out-Null
    return $root
}

function Render-ElementToPngBytes([System.Windows.FrameworkElement]$el, [int]$w, [int]$h) {
    $sz = New-Object System.Windows.Size $w, $h
    $el.Measure($sz); $el.Arrange((New-Object System.Windows.Rect 0, 0, $w, $h)); $el.UpdateLayout()
    $rtb = New-Object System.Windows.Media.Imaging.RenderTargetBitmap $w, $h, 96, 96, ([System.Windows.Media.PixelFormats]::Pbgra32)
    $rtb.Render($el)
    $enc = New-Object System.Windows.Media.Imaging.PngBitmapEncoder
    $enc.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($rtb))
    $ms = New-Object System.IO.MemoryStream; $enc.Save($ms); $bytes = $ms.ToArray(); $ms.Dispose()
    return $bytes
}

[System.IO.File]::WriteAllBytes($Logo1024, (Render-ElementToPngBytes (Build-SwiftFinderLogoElement 1024) 1024 1024))

$sizes = @(256, 128, 64, 48, 32, 24, 16)
$frames = @()
foreach ($s in $sizes) { $frames += ,@($s, (Render-ElementToPngBytes (Build-SwiftFinderLogoElement $s) $s $s)) }

$fs = [System.IO.File]::Create($IconPath)
$bw = New-Object System.IO.BinaryWriter($fs)
$bw.Write([UInt16]0); $bw.Write([UInt16]1); $bw.Write([UInt16]$frames.Count)
$offset = 6 + (16 * $frames.Count)
foreach ($f in $frames) {
    $s = [int]$f[0]; $bytes = [byte[]]$f[1]
    $dimByte = if ($s -ge 256) { [Byte]0 } else { [Byte]$s }
    $bw.Write($dimByte); $bw.Write($dimByte); $bw.Write([Byte]0); $bw.Write([Byte]0)
    $bw.Write([UInt16]1); $bw.Write([UInt16]32); $bw.Write([UInt32]$bytes.Length); $bw.Write([UInt32]$offset)
    $offset += $bytes.Length
}
foreach ($f in $frames) { $bw.Write([byte[]]$f[1]) }
$bw.Close(); $fs.Close()
Write-Host "Generated multi-res icon: $IconPath" -ForegroundColor Green
