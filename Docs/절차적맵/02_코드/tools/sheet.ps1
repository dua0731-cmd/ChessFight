# Compose pictures into one labelled sheet (captions may be Korean).
#   pwsh C:\cf-art\tools\sheet.ps1 -Out out.jpg -Images a.png,b.png -Labels "이전","이후" [-Cols 2] [-CellWidth 1280] [-Title "..."]
param(
    [Parameter(Mandatory = $true)][string]$Out,
    [Parameter(Mandatory = $true)][string[]]$Images,
    [string[]]$Labels = @(),
    [int]$Cols = 2,
    [int]$CellWidth = 1280,
    [string]$Title = "",
    [int]$Quality = 92
)
Add-Type -AssemblyName System.Drawing
$imgs = @()
foreach ($p in $Images) { $imgs += [System.Drawing.Image]::FromFile((Resolve-Path $p)) }
$rows = [math]::Ceiling($imgs.Count / $Cols)
$bar = [int]($CellWidth * 0.045)
$gap = [int]($CellWidth * 0.008)
$titleH = if ($Title) { [int]($CellWidth * 0.06) } else { 0 }
$cellH = @()
for ($r = 0; $r -lt $rows; $r++) {
    $h = 0
    for ($c = 0; $c -lt $Cols; $c++) {
        $i = $r * $Cols + $c
        if ($i -lt $imgs.Count) { $h = [math]::Max($h, [int]($imgs[$i].Height * $CellWidth / $imgs[$i].Width)) }
    }
    $cellH += $h
}
$totalW = $Cols * $CellWidth + ($Cols + 1) * $gap
$totalH = $titleH + $gap
foreach ($ch in $cellH) { $totalH += $ch + $bar + $gap }
$bmp = New-Object System.Drawing.Bitmap $totalW, $totalH
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
$g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAlias
$g.Clear([System.Drawing.Color]::FromArgb(250, 246, 238))
$font = New-Object System.Drawing.Font("Malgun Gothic", [single]($bar * 0.44), [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
$tfont = if ($Title) { New-Object System.Drawing.Font("Malgun Gothic", [single]($titleH * 0.5), [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel) } else { $font }
$brush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(40, 34, 30))
$fmt = New-Object System.Drawing.StringFormat
$fmt.Alignment = [System.Drawing.StringAlignment]::Center
$fmt.LineAlignment = [System.Drawing.StringAlignment]::Center
if ($Title) { $g.DrawString($Title, $tfont, $brush, (New-Object System.Drawing.RectangleF 0, 0, $totalW, $titleH), $fmt) }
$y = $titleH + $gap
for ($r = 0; $r -lt $rows; $r++) {
    for ($c = 0; $c -lt $Cols; $c++) {
        $i = $r * $Cols + $c
        if ($i -ge $imgs.Count) { continue }
        $x = $gap + $c * ($CellWidth + $gap)
        $h = [int]($imgs[$i].Height * $CellWidth / $imgs[$i].Width)
        $g.DrawImage($imgs[$i], $x, $y, $CellWidth, $h)
        if ($i -lt $Labels.Count) {
            $g.DrawString($Labels[$i], $font, $brush, (New-Object System.Drawing.RectangleF $x, ($y + $cellH[$r]), $CellWidth, $bar), $fmt)
        }
    }
    $y += $cellH[$r] + $bar + $gap
}
$codec = [System.Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object { $_.MimeType -eq 'image/jpeg' }
$ep = New-Object System.Drawing.Imaging.EncoderParameters 1
$ep.Param[0] = New-Object System.Drawing.Imaging.EncoderParameter ([System.Drawing.Imaging.Encoder]::Quality, [long]$Quality)
$dir = Split-Path -Parent $Out
if ($dir -and -not (Test-Path $dir)) { New-Item -ItemType Directory -Force $dir | Out-Null }
$bmp.Save($Out, $codec, $ep)
$g.Dispose(); $bmp.Dispose(); foreach ($im in $imgs) { $im.Dispose() }
Write-Output "sheet $Out ${totalW}x${totalH}"
