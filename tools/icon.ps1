param([Parameter(Mandatory = $true)][string]$Path)

# Store the same nine-cell mark at several sizes, including the small tray sizes.
Add-Type -AssemblyName System.Drawing
$sizes = @(16, 20, 24, 32, 40, 48, 64, 128, 256)
$output = [System.IO.BinaryWriter]::new([System.IO.File]::Create($Path))
$mint = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(109, 252, 205))
$ink = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(15, 33, 45))
try {
    $output.Write([UInt16]0)
    $output.Write([UInt16]1)
    $output.Write([UInt16]$sizes.Length)
    $offset = 6 + 16 * $sizes.Length
    $images = [System.Collections.Generic.List[byte[]]]::new()
    foreach ($size in $sizes) {
        $bitmap = [System.Drawing.Bitmap]::new($size, $size)
        $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
        $memory = [System.IO.MemoryStream]::new()
        try {
            $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
            $unit = $size / 16.0
            $graphics.ScaleTransform($unit, $unit)
            $graphics.FillRectangle($mint, 0, 3, 16, 10)
            $graphics.FillRectangle($mint, 3, 0, 10, 16)
            foreach ($x in 0, 10) {
                foreach ($y in 0, 10) { $graphics.FillEllipse($mint, $x, $y, 6, 6) }
            }
            $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::None
            foreach ($x in 3, 7, 11) {
                foreach ($y in 3, 7, 11) {
                    if ($x -eq 7 -and $y -eq 7) { $graphics.FillRectangle($ink, 6, 6, 4, 4) }
                    else { $graphics.FillRectangle($ink, $x, $y, 2, 2) }
                }
            }
            $bitmap.Save($memory, [System.Drawing.Imaging.ImageFormat]::Png)
            $bytes = $memory.ToArray()
            $images.Add($bytes)
            $output.Write([byte]($size % 256))
            $output.Write([byte]($size % 256))
            $output.Write([UInt16]0)
            $output.Write([UInt16]1)
            $output.Write([UInt16]32)
            $output.Write([int]$bytes.Length)
            $output.Write([int]$offset)
            $offset += $bytes.Length
        }
        finally { $memory.Dispose(); $graphics.Dispose(); $bitmap.Dispose() }
    }
    foreach ($bytes in $images) { $output.Write([byte[]]$bytes) }
}
finally { $mint.Dispose(); $ink.Dispose(); $output.Dispose() }
