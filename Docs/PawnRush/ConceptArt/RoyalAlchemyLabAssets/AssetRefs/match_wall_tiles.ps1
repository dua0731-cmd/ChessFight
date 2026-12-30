# Moves the four wall tiles of the T1 sheet to the agreed average colours (always from _before).
Add-Type -AssemblyName System.Drawing
New-Item -ItemType Directory -Force _before | Out-Null
if(-not (Test-Path _before\AL_T1_material_swatches.png)){Copy-Item AL_T1_material_swatches.png _before\}
$t=[Drawing.Image]::FromFile("$PWD\_before\AL_T1_material_swatches.png");$b=New-Object Drawing.Bitmap $t;$t.Dispose()
$k=1
$tiles=@(@('lead',129,0x6A,0x6E,0x77),@('silver',458,0xA3,0xA9,0xB3),@('red',785,0x8E,0x6B,0x64),@('gold',1114,0xD0,0xA2,0x4C))
function Get-Avg($bm,$x0){$s=0,0,0;$n=0;for($y=52;$y -lt 316;$y+=3){for($x=$x0+10;$x -lt $x0+283;$x+=3){$c=$bm.GetPixel([int]($x*$k),[int]($y*$k));$s[0]+=$c.R;$s[1]+=$c.G;$s[2]+=$c.B;$n++}};,@(($s[0]/$n),($s[1]/$n),($s[2]/$n))}
foreach($q in $tiles){
 $a=Get-Avg $b $q[1]
 $m=New-Object Drawing.Imaging.ColorMatrix;$m.Matrix00=$q[2]/$a[0];$m.Matrix11=$q[3]/$a[1];$m.Matrix22=$q[4]/$a[2]
 $ia=New-Object Drawing.Imaging.ImageAttributes;$ia.SetColorMatrix($m)
 $r=New-Object Drawing.Rectangle ($q[1]+2),44,290,280
 $part=$b.Clone($r,$b.PixelFormat);$g=[Drawing.Graphics]::FromImage($b);$g.DrawImage($part,$r,0,0,$r.Width,$r.Height,[Drawing.GraphicsUnit]::Pixel,$ia);$g.Dispose();$part.Dispose()
 $z=Get-Avg $b $q[1]
 '{0}: {1:0},{2:0},{3:0} -> {4:0},{5:0},{6:0}' -f $q[0],$a[0],$a[1],$a[2],$z[0],$z[1],$z[2]
}
$b.Save("$PWD\AL_T1_material_swatches.png")
