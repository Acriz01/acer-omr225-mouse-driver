param([string]$MacProject)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase
$win = Join-Path $PSScriptRoot 'src/Omr225.App'
# Rebuild the Windows icon from the vector source. The companion bundle is optional.
if ($MacProject -and !(Test-Path -LiteralPath (Join-Path $MacProject 'Info.plist'))) {throw "Missing macOS project Info.plist"}
$source = Get-Content -LiteralPath (Join-Path $win 'AppMark.xaml') -Encoding UTF8 -Raw
function Get-MarkPng([int]$Size, [double]$Inset) {
    $mark = [Windows.Markup.XamlReader]::Parse($source)
    $box = [Windows.Controls.Viewbox]::new()
    $box.Child = $mark
    $box.Margin = [Windows.Thickness]::new($Size * $Inset)
    $box.Measure([Windows.Size]::new($Size, $Size))
    $box.Arrange([Windows.Rect]::new(0, 0, $Size, $Size))
    $box.UpdateLayout()
    $bitmap = [Windows.Media.Imaging.RenderTargetBitmap]::new($Size, $Size, 96, 96, [Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($box)
    $encoder = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $stream = [IO.MemoryStream]::new()
    $encoder.Save($stream)
    $bytes = $stream.ToArray()
    $stream.Dispose()
    return ,$bytes
}
$images = [ordered]@{}
foreach ($size in 16,20,24,32,40,48,64,128,256) {
    $images.Add($size,(Get-MarkPng $size 0))
}
$writer = [IO.BinaryWriter]::new([IO.File]::Create((Join-Path $win 'Omr225.ico')))
try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$images.Count)
    $offset = 6 + 16 * $images.Count
    foreach ($entry in $images.GetEnumerator()) {
        $writer.Write([byte]($entry.Key % 256))
        $writer.Write([byte]($entry.Key % 256))
        $writer.Write([uint16]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([int]$entry.Value.Length)
        $writer.Write([int]$offset)
        $offset += $entry.Value.Length
    }
    foreach ($bytes in $images.Values) { $writer.Write([byte[]]$bytes) }
} finally { $writer.Dispose() }
if (!$MacProject) { return }
# ICNS chunk lengths include the eight-byte chunk header and use network byte order.
$types = [ordered]@{'icp4'=16;'icp5'=32;'icp6'=64;'ic07'=128;'ic08'=256;'ic09'=512;'ic10'=1024}
$writer = [IO.BinaryWriter]::new([IO.File]::Create((Join-Path $MacProject 'Omr225.icns')))
try {
    $writer.Write([Text.Encoding]::ASCII.GetBytes('icns'))
    $writer.Write([int]0)
    foreach ($entry in $types.GetEnumerator()) {
        $bytes = Get-MarkPng $entry.Value 0.09
        $writer.Write([Text.Encoding]::ASCII.GetBytes($entry.Key))
        $writer.Write([Net.IPAddress]::HostToNetworkOrder([int]($bytes.Length + 8)))
        $writer.Write([byte[]]$bytes)
    }
    $length = $writer.BaseStream.Length
    $writer.BaseStream.Position = 4
    $writer.Write([Net.IPAddress]::HostToNetworkOrder([int]$length))
} finally { $writer.Dispose() }
