# film_sheet.ps1 -Dir <run folder> -Pre rm_croc_film_catch_side_ -From 10 -To 60 -Step 2 -Cols 5 -W 380 -Out x.jpg [-Crop x,y,w,h (of 640x400)]: a sheet of a film's frames, numbered
param([string]$Dir,[string]$Pre,[int]$From=0,[int]$To=9999,[int]$Step=1,[int]$Cols=5,[int]$W=380,[string]$Out,[int[]]$Crop=@(0,0,640,400))
Add-Type -AssemblyName System.Drawing
$f=@(); for($i=$From;$i -le $To;$i+=$Step){ $p=Join-Path $Dir ($Pre+$i.ToString('0000')+'.jpg'); if(Test-Path $p){$f+=,@($i,$p)} elseif ($i -gt $From+2000){break} }
if(!$f.Count){'none';exit}
$H=[int]($W*$Crop[3]/$Crop[2]); $rows=[math]::Ceiling($f.Count/$Cols)
$b=New-Object System.Drawing.Bitmap(($W*$Cols),($H*$rows)); $g=[System.Drawing.Graphics]::FromImage($b); $g.InterpolationMode='HighQualityBicubic'
$font=New-Object System.Drawing.Font('Consolas',11); $n=0
foreach($x in $f){ $im=[System.Drawing.Image]::FromFile($x[1]); $c=$n%$Cols; $r=[math]::Floor($n/$Cols)
 $g.DrawImage($im,(New-Object System.Drawing.Rectangle(($c*$W),($r*$H),$W,$H)),(New-Object System.Drawing.Rectangle($Crop[0],$Crop[1],$Crop[2],$Crop[3])),[System.Drawing.GraphicsUnit]::Pixel)
 $g.DrawString("$($x[0])",$font,[System.Drawing.Brushes]::Yellow,($c*$W+3),($r*$H+2)); $im.Dispose(); $n++ }
$enc=[System.Drawing.Imaging.ImageCodecInfo]::GetImageEncoders()|?{$_.MimeType -eq 'image/jpeg'}; $ep=New-Object System.Drawing.Imaging.EncoderParameters(1); $ep.Param[0]=New-Object System.Drawing.Imaging.EncoderParameter([System.Drawing.Imaging.Encoder]::Quality,[long]88)
$b.Save($Out,$enc,$ep); $g.Dispose(); $b.Dispose(); "$n -> $Out"
