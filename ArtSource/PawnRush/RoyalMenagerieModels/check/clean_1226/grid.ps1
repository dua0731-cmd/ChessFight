param($glob,$out,[int]$cols=3,[int]$w=640)
Add-Type -AssemblyName System.Drawing
$n=@(Get-ChildItem $glob | Sort-Object Name | ForEach-Object FullName); $p0=[Drawing.Image]::FromFile($n[0]); $h=[int]($w*$p0.Height/$p0.Width); $p0.Dispose()
$rows=[int][math]::Ceiling($n.Count/$cols);$W2=$w*$cols;$H2=$h*$rows;$b=New-Object Drawing.Bitmap $W2,$H2;$g=[Drawing.Graphics]::FromImage($b);$g.InterpolationMode='HighQualityBicubic'
$f=New-Object Drawing.Font 'Arial',14
for($i=0;$i -lt $n.Count;$i++){$p=[Drawing.Image]::FromFile($n[$i]);$x=($i%$cols)*$w;$y=[int][math]::Floor($i/$cols)*$h;$g.DrawImage($p,$x,$y,$w,$h);$g.DrawString([IO.Path]::GetFileNameWithoutExtension($n[$i]),$f,[Drawing.Brushes]::White,$x+6,$y+4);$p.Dispose()}
$b.Save($out,[Drawing.Imaging.ImageFormat]::Jpeg);$g.Dispose();$b.Dispose()
