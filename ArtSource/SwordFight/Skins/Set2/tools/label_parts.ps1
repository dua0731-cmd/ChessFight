param([string]$In, [string]$Labels, [string]$Out, [int]$Size = 13)
# Sword skins Set2: draw the part numbers (labels_<view>.tsv from part_map.py: part, x, y, samples) on a render.
Add-Type -AssemblyName System.Drawing
$src = [System.Drawing.Image]::FromFile($In)
$bmp = New-Object System.Drawing.Bitmap $src.Width, $src.Height
$g = [System.Drawing.Graphics]::FromImage($bmp); $g.DrawImage($src, 0, 0, $src.Width, $src.Height); $src.Dispose()
$g.TextRenderingHint = 'AntiAliasGridFit'
$font = New-Object System.Drawing.Font 'Arial', $Size, ([System.Drawing.FontStyle]::Bold)
$bg = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(215, 255, 255, 255))
foreach ($line in Get-Content $Labels) {
  $f = $line -split "`t"; if ($f.Count -lt 3) { continue }
  $t = $f[0]; $x = [double]$f[1]; $y = [double]$f[2]
  $sz = $g.MeasureString($t, $font)
  $rx = [float]($x - $sz.Width / 2); $ry = [float]($y - $sz.Height / 2)
  $g.FillRectangle($bg, $rx, $ry, $sz.Width, $sz.Height)
  $g.DrawRectangle([System.Drawing.Pens]::Black, $rx, $ry, $sz.Width, $sz.Height)
  $g.DrawString($t, $font, [System.Drawing.Brushes]::Black, $rx, $ry)
}
$bmp.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png); $g.Dispose(); $bmp.Dispose()
