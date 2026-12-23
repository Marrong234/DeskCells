# Regenerates desktop-zones.ico from the shapes in desktop-zones.svg (keep the two in step).
# Every size is drawn from the vector shapes, with the straight edges moved to whole pixels.
param([string]$Path = "$PSScriptRoot\desktop-zones.ico")

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore, WindowsBase

# Pixel positions of the SVG coordinates 44, 56, 80 and 92 at each size.
$edges = [ordered]@{
    16  = 5, 7, 10, 12
    20  = 7, 9, 12, 14
    24  = 8, 10, 15, 17
    32  = 11, 14, 20, 23
    40  = 14, 18, 25, 29
    48  = 17, 21, 30, 34
    64  = 22, 28, 40, 46
    256 = 88, 112, 160, 184
}

function New-Frame([int]$size, [int[]]$edge) {
    $column, $green, $bar, $orange = $edge
    $scale = $size / 128
    $r = 12 * $scale
    $i = 8 * $scale
    $blue = (
        "M$r,0 H$($bar - $r) Q$bar,0 $bar,$r V$($column - $r) Q$bar,$column $($bar - $r),$column " +
        "H$($column + $i) Q$column,$column $column,$($column + $i) V$($size - $r) Q$column,$size $($column - $r),$size " +
        "H$r Q0,$size 0,$($size - $r) V$r Q0,0 $r,0 Z")

    $visual = New-Object Windows.Media.DrawingVisual
    $dc = $visual.RenderOpen()
    $dc.DrawGeometry('#3C55F5', $null, [Windows.Media.Geometry]::Parse($blue))
    $dc.DrawRoundedRectangle('#FFB226', $null, "$orange,0,$($size - $orange),$($size - $orange)", 10 * $scale, 10 * $scale)
    $dc.DrawRoundedRectangle('#00C6A1', $null, "$green,$green,$($size - $green),$($size - $green)", 16 * $scale, 16 * $scale)
    $dc.Close()

    $target = New-Object Windows.Media.Imaging.RenderTargetBitmap $size, $size, 96, 96, ([Windows.Media.PixelFormats]::Pbgra32)
    $target.Render($visual)
    New-Object Windows.Media.Imaging.FormatConvertedBitmap $target, ([Windows.Media.PixelFormats]::Bgra32), $null, 0
}

function ConvertTo-IconImage($frame) {
    $size = $frame.PixelWidth
    $stream = New-Object IO.MemoryStream
    if ($size -ge 256) {
        $png = New-Object Windows.Media.Imaging.PngBitmapEncoder
        $png.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($frame))
        $png.Save($stream)
        return , $stream.ToArray()
    }

    # Smaller sizes are 32-bit bitmaps, bottom row first, then a transparency mask left empty because alpha is used.
    $stride = $size * 4
    $pixels = New-Object byte[] ($stride * $size)
    $frame.CopyPixels($pixels, $stride, 0)
    $writer = New-Object IO.BinaryWriter $stream
    foreach ($value in 40, $size, ($size * 2)) { $writer.Write([int]$value) }
    $writer.Write([int16]1)
    $writer.Write([int16]32)
    $writer.Write((New-Object byte[] 24))
    for ($y = $size - 1; $y -ge 0; $y--) { $writer.Write($pixels, $y * $stride, $stride) }
    $writer.Write((New-Object byte[] ([math]::Ceiling($size / 32) * 4 * $size)))
    , $stream.ToArray()
}

$images = foreach ($size in $edges.Keys) {
    [pscustomobject]@{ Size = $size; Bytes = ConvertTo-IconImage (New-Frame $size $edges[[object]$size]) }
}

$stream = New-Object IO.MemoryStream
$writer = New-Object IO.BinaryWriter $stream
foreach ($value in 0, 1, $images.Count) { $writer.Write([int16]$value) }
$offset = 6 + 16 * $images.Count
foreach ($image in $images) {
    $side = [byte]($image.Size % 256) # 0 means 256
    $writer.Write([byte[]]($side, $side, 0, 0))
    $writer.Write([int16]1)
    $writer.Write([int16]32)
    $writer.Write([int]$image.Bytes.Length)
    $writer.Write([int]$offset)
    $offset += $image.Bytes.Length
}
foreach ($image in $images) { $writer.Write([byte[]]$image.Bytes) }
[IO.File]::WriteAllBytes($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Path), $stream.ToArray())
