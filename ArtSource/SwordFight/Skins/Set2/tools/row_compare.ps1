param([string]$Out, [string]$Title, [string[]]$Items)
Add-Type -AssemblyName System.Drawing
$W = 420; $H = 760; $top = 90; $n = $Items.Count / 2
$bmp = New-Object System.Drawing.Bitmap ($W * $n), ($H + $top)
$g = [System.Drawing.Graphics]::FromImage($bmp); $g.InterpolationMode = 'HighQualityBicubic'; $g.Clear([System.Drawing.Color]::White)
$fontT = New-Object System.Drawing.Font 'Malgun Gothic', 22, ([System.Drawing.FontStyle]::Bold)
$font = New-Object System.Drawing.Font 'Malgun Gothic', 16
$g.DrawString($Title, $fontT, [System.Drawing.Brushes]::Black, 10, 6)
for ($i = 0; $i -lt $n; $i++) {
  $f = $Items[2 * $i]; $lab = $Items[2 * $i + 1]
  $g.DrawString($lab, $font, [System.Drawing.Brushes]::DimGray, $i * $W + 10, 52)
  if (Test-Path $f) {
    $img = [System.Drawing.Image]::FromFile($f)
    # PowerShell names ignore case: $dw / $dh, not $w / $h, or the panel size $W / $H is overwritten.
    $sc = [Math]::Min($W / $img.Width, $H / $img.Height); $dw = [int]($img.Width * $sc); $dh = [int]($img.Height * $sc)
    $g.DrawImage($img, $i * $W + [int](($W - $dw) / 2), $top + [int](($H - $dh) / 2), $dw, $dh); $img.Dispose()
  } else { $g.DrawString('없음', $font, [System.Drawing.Brushes]::Gray, $i * $W + 180, 400) }
}
$bmp.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png); $g.Dispose(); $bmp.Dispose()
