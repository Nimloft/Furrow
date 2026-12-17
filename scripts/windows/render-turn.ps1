# Render the single-path Turn SVG at each Windows icon size.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore,WindowsBase,PresentationFramework
$root = Split-Path (Split-Path $PSScriptRoot)
$folder = Join-Path $root 'assets/branding/generated'
[xml]$svg = Get-Content (Join-Path $root 'assets/branding/turn.svg') -Raw
$mark = [Windows.Media.Geometry]::Parse($svg.svg.path.d)
$gold = [Windows.Media.Brush]$svg.svg.path.fill
function Render-TurnMark([int]$size, [bool]$tile) {
    $visual = [Windows.Media.DrawingVisual]::new()
    $context = $visual.RenderOpen()
    $context.PushTransform([Windows.Media.ScaleTransform]::new($size/32, $size/32))
    if ($tile) {
        $context.DrawRoundedRectangle([Windows.Media.Brush]'#111214', $null, [Windows.Rect]::new(0,0,32,32), 6, 6)
    }
    $context.DrawGeometry($gold, $null, $mark)
    $context.Pop()
    $context.Close()
    $bitmap = [Windows.Media.Imaging.RenderTargetBitmap]::new($size,$size,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($visual)
    $png = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $png.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $stream = [IO.MemoryStream]::new()
    try { $png.Save($stream); return ,$stream.ToArray() } finally { $stream.Dispose() }
}
[IO.File]::WriteAllBytes("$folder/logo-1440.png", (Render-TurnMark 1440 $false))
$sizes = 16,20,24,32,40,48,64,96,128,256
$images = @{}
foreach ($size in $sizes + 512) {
    $images[$size] = Render-TurnMark $size $true
    if ($size -in 48,64,128,256,512) {
        [IO.File]::WriteAllBytes("$folder/icon-$size.png", $images[$size])
    }
}
$output = [IO.MemoryStream]::new()
$writer = [IO.BinaryWriter]::new($output)
try {
    $writer.Write([uint16]0); $writer.Write([uint16]1); $writer.Write([uint16]$sizes.Count)
    $offset = 6 + 16 * $sizes.Count
    foreach ($size in $sizes) {
        $writer.Write([byte]($size % 256)); $writer.Write([byte]($size % 256))
        $writer.Write([uint16]0); $writer.Write([uint16]1); $writer.Write([uint16]32)
        $writer.Write([int]$images[$size].Length); $writer.Write([int]$offset)
        $offset += $images[$size].Length
    }
    foreach ($size in $sizes) { $writer.Write([byte[]]$images[$size]) }
    [IO.File]::WriteAllBytes("$root/packaging/windows/furrow.ico", $output.ToArray())
} finally { $writer.Dispose() }
