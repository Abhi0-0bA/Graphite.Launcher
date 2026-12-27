# Publisher: Abhiraj Singh
# Render Graphite's folded G from a 100-unit master into native Windows assets.
# Run from an STA PowerShell on Windows. No downloads or design tools required.
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName PresentationCore, WindowsBase
$assets = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot "..\GraphiteLauncher\Assets"))

function New-GraphitePng([int]$width, [int]$height, [double]$scale = 1) {
    $visual = [System.Windows.Media.DrawingVisual]::new()
    $dc = $visual.RenderOpen()
    $side = [math]::Min($width, $height) * $scale
    $dc.PushTransform([System.Windows.Media.TranslateTransform]::new(($width-$side)/2, ($height-$side)/2))
    $dc.PushTransform([System.Windows.Media.ScaleTransform]::new($side/100, $side/100))
    $shell = [System.Windows.Media.LinearGradientBrush]::new([System.Windows.Media.Color]::FromRgb(51,52,55),
        [System.Windows.Media.Color]::FromRgb(12,13,15), 65.0)
    $rim = [System.Windows.Media.Pen]::new([System.Windows.Media.Brushes]::DimGray, 1)
    $dc.DrawRoundedRectangle($shell, $rim, [System.Windows.Rect]::new(1,1,98,98), 24, 24)
    # A cut in the right facet opens the G, with a diagonal return across its counter.
    $faces = @(
        @('#FAFAFA','M 50,12 L 82,30 L 70,37 L 50,26 L 29,38 L 17,31 Z'),
        @('#D4D6D9','M 17,31 L 29,38 L 29,62 L 17,69 Z'),
        @('#9EA3AB','M 17,69 L 29,62 L 50,74 L 50,88 Z'),
        @('#F8F8F9','M 50,74 L 71,62 L 71,56 L 44,56 L 51,44 L 83,44 L 83,69 L 50,88 Z')
    )
    foreach ($face in $faces) {
        $ink = [System.Windows.Media.BrushConverter]::new().ConvertFromString($face[0])
        $dc.DrawGeometry($ink, $null, [System.Windows.Media.Geometry]::Parse($face[1]))
    }
    $dc.Pop(); $dc.Pop(); $dc.Close()
    $bitmap = [System.Windows.Media.Imaging.RenderTargetBitmap]::new($width,$height,96,96,[System.Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($visual)
    $encoder = [System.Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $buffer = [IO.MemoryStream]::new()
    try { $encoder.Save($buffer); return ,$buffer.ToArray() } finally { $buffer.Dispose() }
}

$tiles = @{
    'Square150x150Logo.scale-200.png' = @(300,300,0.78)
    'Square44x44Logo.scale-200.png' = @(88,88,1)
    'Wide310x150Logo.scale-200.png' = @(620,300,0.78)
    'StoreLogo.png' = @(50,50,1)
    'LockScreenLogo.scale-200.png' = @(48,48,1)
    'SplashScreen.scale-200.png' = @(1240,600,0.44)
}
foreach ($name in $tiles.Keys) {
    $argsForTile = $tiles[$name]
    [IO.File]::WriteAllBytes((Join-Path $assets $name), (New-GraphitePng @argsForTile))
}
$sizes = @(16,20,24,32,40,48,64,96,128,256)
$images = @{}
$buffer = [IO.MemoryStream]::new()
$writer = [IO.BinaryWriter]::new($buffer)
try {
    $writer.Write([uint16]0); $writer.Write([uint16]1); $writer.Write([uint16]$sizes.Count)
    $offset = 6 + 16 * $sizes.Count
    foreach ($size in $sizes) {
        $image = New-GraphitePng $size $size
        $images[$size] = $image
        if ($size -in 16,24,32,48,256) {
            [IO.File]::WriteAllBytes((Join-Path $assets "Square44x44Logo.targetsize-${size}_altform-unplated.png"), $image)
        }
        $writer.Write([byte]($size % 256)); $writer.Write([byte]($size % 256))
        $writer.Write([uint16]0); $writer.Write([uint16]1); $writer.Write([uint16]32)
        $writer.Write([uint32]$image.Length); $writer.Write([uint32]$offset)
        $offset += $image.Length
    }
    foreach ($size in $sizes) { $writer.Write([byte[]]$images[$size]) }
    [IO.File]::WriteAllBytes((Join-Path $assets 'Graphite\Graphite.ico'), $buffer.ToArray())
} finally { $writer.Dispose(); $buffer.Dispose() }
