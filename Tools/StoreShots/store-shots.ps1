# Store pictures of a finished build (StoreShots.cs says how): silent, no window, BelowNormal, without Steam, in a copy.
#   powershell -ExecutionPolicy Bypass -File store-shots.ps1 -Build "<finished build>" -Root C:\cf-aitxma\store -Jobs jobs.txt [-Only "trial_*,zoo_*"]
# A line of jobs.txt: "<name> rush <map> <seed> <from> <to> [more switches]" or "<name> sword <seed> <from> <to> [more switches]".
# A job whose folder has a notes.txt that ends in "done" is not made again. Each job leaves <Root>\out\<name>: the large pictures,
# small ones, pictures.csv and sheet_<name>_1.jpg ... (25 small ones on each, with their numbers), to choose from.
#   ... -Pick picks.txt -PickOut <folder> [-PickSize 2560x1440]   only copies what was chosen, scaled down from the large ones:
#       a line "<new name> <job> <picture number>", for example "01_zoo zoo_a 0042"
# The build is only read: the copy is hard links to its files (same disk, no space taken) and real copies of the five files that
# are changed. Only processes this script started are ever stopped.
# -WaitMinutes: how long to wait for the owner's match or game to end; one that starts in the middle stops the job, which is made
# again afterwards.
# Direct3D 11: on Direct3D 12 a release build of Unity 6000.3.11f1 closes itself a few seconds into taking pictures.
param(
    [string]$Build = '',
    [string]$Root = 'C:\cf-aitxma\store',
    [string]$Jobs = '',
    [string]$Only = '',
    [string]$Size = '3840x2160',
    [string]$Sets = 'cf.s2.preset=4',
    [string]$Unity = '',
    [int]$Minutes = 10,
    [int]$WaitMinutes = 0,
    [double]$FloorGB = 8,
    [string]$Pick = '',
    [string]$PickOut = '',
    [string]$PickSize = '2560x1440'
)
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
if ($Jobs -eq '') { $Jobs = Join-Path $here 'jobs.txt' }
$latin = [Text.Encoding]::GetEncoding(28591)
function Say($s) { '{0:HH:mm:ss} {1}' -f (Get-Date), $s }
Add-Type -AssemblyName System.Drawing
$jpeg = [Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object { $_.MimeType -eq 'image/jpeg' } | Select-Object -First 1
function SaveJpeg([Drawing.Bitmap]$picture, [string]$file, [int]$quality) {
    $how = New-Object Drawing.Imaging.EncoderParameters 1
    $how.Param[0] = New-Object Drawing.Imaging.EncoderParameter ([Drawing.Imaging.Encoder]::Quality), ([long]$quality)
    $picture.Save($file, $jpeg, $how)
}

if ($Pick -ne '') {
    New-Item -ItemType Directory -Force $PickOut | Out-Null
    $w, $h = $PickSize -split 'x' | ForEach-Object { [int]$_ }
    foreach ($line in Get-Content $Pick) {
        $p = $line.Trim() -split '\s+'; if ($p.Count -lt 3 -or $p[0].StartsWith('#')) { continue }
        $from = Get-ChildItem (Join-Path $Root "out\$($p[1])") -Filter "$($p[2])_*.jpg" | Select-Object -First 1
        if (-not $from) { Say "not there: $line"; continue }
        $a = [Drawing.Bitmap]::FromFile($from.FullName); $b = New-Object Drawing.Bitmap $w, $h, ([Drawing.Imaging.PixelFormat]::Format24bppRgb)
        $g = [Drawing.Graphics]::FromImage($b); $g.InterpolationMode = 'HighQualityBicubic'; $g.PixelOffsetMode = 'HighQuality'; $g.CompositingQuality = 'HighQuality'
        $edge = New-Object Drawing.Imaging.ImageAttributes; $edge.SetWrapMode([Drawing.Drawing2D.WrapMode]::TileFlipXY)
        $g.DrawImage($a, (New-Object Drawing.Rectangle 0, 0, $w, $h), 0, 0, $a.Width, $a.Height, [Drawing.GraphicsUnit]::Pixel, $edge)
        $g.Dispose(); SaveJpeg $b (Join-Path $PickOut "$($p[0]).jpg") 95; $a.Dispose(); $b.Dispose()
        Say "$($p[0]).jpg from $($p[1])\$($from.Name), $([math]::Round((Get-Item (Join-Path $PickOut "$($p[0]).jpg")).Length / 1MB, 1)) MB"
    }
    exit 0
}

function Busy {
    if (Get-Process | Where-Object { $_.ProcessName -like 'League of Legends*' }) { return 'a League match is on' }
    $mine = Join-Path $Root 'player'
    foreach ($p in @(Get-Process ChessFight, ChessFighter -ErrorAction SilentlyContinue)) { $path = ''; try { $path = $p.Path } catch { }; if ($path -and -not $path.StartsWith($mine, 'OrdinalIgnoreCase') -and $path -notlike '*\cf-*') { return "the owner's game is running: $path" } }
    return ''
}
function WaitFree {
    $t = Get-Date; $said = ''
    while ($why = Busy) {
        if ($why -ne $said) { Say "waiting: $why"; $said = $why }
        if (((Get-Date) - $t).TotalMinutes -ge $WaitMinutes) { Say 'waited long enough, nothing more is made'; exit 3 }
        Start-Sleep -Seconds 15
    }
}
WaitFree
$player = Join-Path $Root 'player'
if ($Build -eq '' -and -not (Test-Path "$player\STORE_COPY.txt")) { Say 'say which finished build: -Build "<folder>"'; exit 2 }
New-Item -ItemType Directory -Force $Root | Out-Null
$drive = (Get-Item $Root).PSDrive.Name
if ((Get-PSDrive $drive).Free / 1GB -lt $FloorGB) { Say "less than $FloorGB GB free on $drive"; exit 4 }

$changed = @('globalgamemanagers', 'app.info', 'boot.config', 'ScriptingAssemblies.json', 'RuntimeInitializeOnLoads.json')
if (-not (Test-Path "$player\STORE_COPY.txt")) {
    $n = 0
    $Build = (Resolve-Path $Build).Path.TrimEnd('\')
    foreach ($f in Get-ChildItem -LiteralPath $Build -Recurse -File) {
        $rel = $f.FullName.Substring($Build.Length + 1)
        if ($rel -like '*steam_api64.dll' -or $rel -like '*steam_appid.txt' -or $rel -like '*DoNotShip*' -or $rel -like '*DontShip*' -or $rel -like '*.pdb') { continue }
        $target = Join-Path $player $rel
        New-Item -ItemType Directory -Force (Split-Path $target) | Out-Null
        if ($changed -contains $f.Name) { Copy-Item -LiteralPath $f.FullName $target } else { New-Item -ItemType HardLink -Path $target -Target $f.FullName | Out-Null }
        $n++
    }
    Set-Content "$player\STORE_COPY.txt" $Build
    Say "copy made: $n files of $Build"
} elseif ($Build -ne '' -and (Get-Content "$player\STORE_COPY.txt" -TotalCount 1) -ne (Resolve-Path $Build).Path.TrimEnd('\')) {
    Say "the copy in $player is of another build ($(Get-Content "$player\STORE_COPY.txt" -TotalCount 1)): take it away first, or give another -Root"; exit 6
}
$exe = Get-ChildItem -LiteralPath $player -Filter *.exe | Where-Object { Test-Path -LiteralPath (Join-Path $player ($_.BaseName + '_Data')) } | Select-Object -First 1
$data = Join-Path $player ($exe.BaseName + '_Data'); $managed = Join-Path $data 'Managed'
if (Get-ChildItem $player -Recurse -Filter steam_api64.dll) { Say 'steam_api64.dll is in the copy'; exit 5 }

# its own product name (same length): its own settings and logs
$manager = Join-Path $data 'globalgamemanagers'
$bytes = [IO.File]::ReadAllBytes($manager); $text = $latin.GetString($bytes); $prefix = -join ([char]12, [char]0, [char]0, [char]0); $k = 0
$at = $text.IndexOf($prefix + 'ChessFighter', [StringComparison]::Ordinal)
while ($at -ge 0) { $latin.GetBytes('ChessFightSt').CopyTo($bytes, $at + 4); $k++; $at = $text.IndexOf($prefix + 'ChessFighter', $at + 4, [StringComparison]::Ordinal) }
if ($k -gt 0) { [IO.File]::WriteAllBytes($manager, $bytes) } elseif ($text.IndexOf($prefix + 'ChessFightSt', [StringComparison]::Ordinal) -lt 0) { throw 'The product name was not found: it would use the player''s own settings.' }
$info = Join-Path $data 'app.info'; if (Test-Path $info) { [IO.File]::WriteAllText($info, ([IO.File]::ReadAllText($info) -replace 'ChessFighter', 'ChessFightSt')) }
$boot = Join-Path $data 'boot.config'
if (Test-Path $boot) { [IO.File]::WriteAllLines($boot, @([IO.File]::ReadAllLines($boot) | Where-Object { $_ -notmatch '^(player-connection|wait-for-managed-debugger|wait-for-native-debugger)' })) }

# the driver, compiled against this very build (into a folder of its own under its real name: the name of the file is the name of the assembly)
if ($Unity -eq '') { $Unity = Get-ChildItem 'C:\Program Files\Unity\Hub\Editor' -Directory | Where-Object { $_.Name -like '6000.3.11*' } | Select-Object -First 1 -ExpandProperty FullName }
if (-not $Unity) { $Unity = Get-ChildItem 'C:\Program Files\Unity\Hub\Editor' -Directory | Sort-Object Name -Descending | Select-Object -First 1 -ExpandProperty FullName }
$ud = Join-Path $Unity 'Editor\Data'
$csc = Get-ChildItem -LiteralPath $ud -Recurse -Filter csc.dll -ErrorAction SilentlyContinue | Select-Object -First 1
$dotnet = Get-ChildItem -LiteralPath $ud -Recurse -Filter dotnet.exe -ErrorAction SilentlyContinue | Select-Object -First 1
$made = Join-Path $Root 'compiled'; New-Item -ItemType Directory -Force $made | Out-Null
$dll = Join-Path $made 'CfStoreShots.dll'
$lines = @('-nologo', '-noconfig', '-nostdlib+', '-target:library', '-langversion:9', '-nowarn:0618,0619,1701,1702,0169,0414,0649', "-out:`"$dll`"")
$lines += Get-ChildItem -LiteralPath $managed -Filter *.dll | Where-Object { $_.Name -ne 'CfStoreShots.dll' } | ForEach-Object { "-r:`"$($_.FullName)`"" }
$lines += "`"$(Join-Path $here 'StoreShots.cs')`""
$rsp = Join-Path $Root 'compile.rsp'; [IO.File]::WriteAllLines($rsp, $lines)
& $dotnet.FullName $csc.FullName "@$rsp"
if ($LASTEXITCODE -ne 0) { throw 'StoreShots.cs did not compile against this build.' }
Copy-Item $dll (Join-Path $managed 'CfStoreShots.dll') -Force
$file = Join-Path $data 'ScriptingAssemblies.json'; $json = [IO.File]::ReadAllText($file) | ConvertFrom-Json
if ($json.names -notcontains 'CfStoreShots.dll') { $json.names = @($json.names) + 'CfStoreShots.dll'; $json.types = @($json.types) + 16; [IO.File]::WriteAllText($file, ($json | ConvertTo-Json -Compress -Depth 6)) }
$file = Join-Path $data 'RuntimeInitializeOnLoads.json'; $json = [IO.File]::ReadAllText($file) | ConvertFrom-Json
if (@($json.root | Where-Object { $_.assemblyName -eq 'CfStoreShots' }).Count -eq 0) {
    $json.root = @($json.root) + [pscustomobject]@{ assemblyName = 'CfStoreShots'; nameSpace = ''; className = 'CfStoreShots'; methodName = 'Boot'; loadTypes = 1; isUnityClass = $false }
    [IO.File]::WriteAllText($file, ($json | ConvertTo-Json -Compress -Depth 6))
}

function Run([string]$out, [string[]]$more, [int]$limit) {
    New-Item -ItemType Directory -Force $out | Out-Null
    $a = @('-batchmode', '-force-d3d11', '-logFile', "`"$out\player.log`"", '-store', "`"$out`"") + $more
    $t0 = Get-Date; $p = Start-Process -FilePath $exe.FullName -ArgumentList $a -WorkingDirectory $player -PassThru -WindowStyle Hidden
    try { $p.PriorityClass = 'BelowNormal' } catch { }
    $script:stopped = $false
    while (-not $p.HasExited) {
        Start-Sleep -Milliseconds 500
        $stop = Busy; if ($stop) { $script:stopped = $true }; if (-not $stop -and ((Get-Date) - $t0).TotalMinutes -gt $limit) { $stop = 'too long' }; if (-not $stop -and (Get-PSDrive $drive).Free / 1GB -lt 4) { $stop = 'the disk is nearly full' }
        if ($stop) { Say "stopping our own process $($p.Id): $stop"; Stop-Process -Id $p.Id -Force; $p.WaitForExit() }
    }
    Say ("{0}: exit {1}, {2:N0} s, {3} pictures, {4:N0} MB; exceptions in its log: {5}" -f (Split-Path $out -Leaf), $p.ExitCode, ((Get-Date) - $t0).TotalSeconds, @(Get-ChildItem $out -Filter '0*.jpg').Count, ((Get-ChildItem $out -File | Measure-Object Length -Sum).Sum / 1MB), @(Select-String -Path "$out\player.log" -Pattern 'Exception' -ErrorAction SilentlyContinue).Count)
}

function Sheets([string]$out, [string]$name) {
    $all = @(Get-ChildItem $out -Filter 'small_*.jpg' | Sort-Object Name); $cols = 5; $w = 384; $h = 216; $n = 0
    $font = New-Object Drawing.Font 'Arial', 15, ([Drawing.FontStyle]::Bold)
    for ($i = 0; $i -lt $all.Count; $i += 25) {
        $part = @($all[$i..([math]::Min($i + 24, $all.Count - 1))]); $rows = [math]::Ceiling($part.Count / $cols); $n++
        $sheet = New-Object Drawing.Bitmap ($cols * $w), ($rows * $h); $g = [Drawing.Graphics]::FromImage($sheet); $g.InterpolationMode = 'HighQualityBicubic'
        for ($j = 0; $j -lt $part.Count; $j++) {
            $x = ($j % $cols) * $w; $y = [math]::Floor($j / $cols) * $h
            $s = [Drawing.Bitmap]::FromFile($part[$j].FullName); $g.DrawImage($s, $x, $y, $w, $h); $s.Dispose()
            $word = $part[$j].BaseName -replace '^small_', ''
            $g.DrawString($word, $font, [Drawing.Brushes]::Black, $x + 7, $y + 5); $g.DrawString($word, $font, [Drawing.Brushes]::Yellow, $x + 5, $y + 3)
        }
        $g.Dispose(); SaveJpeg $sheet (Join-Path $out "sheet_${name}_$n.jpg") 86; $sheet.Dispose()
    }
    Say "${name}: $n sheets"
}

if ($Sets -ne '') { Run (Join-Path $Root 'sets') @('-storeSets', $Sets) 3 }
$wanted = @($Only -split ',' | Where-Object { $_ -ne '' })
foreach ($line in Get-Content $Jobs) {
    $w = @([regex]::Matches($line, '"[^"]*"|\S+') | ForEach-Object { $_.Value }); if ($w.Count -lt 5 -or $w[0].StartsWith('#')) { continue }
    if ($wanted.Count -and -not ($wanted | Where-Object { $w[0] -like $_ })) { continue }
    $out = Join-Path $Root ("out\" + $w[0])
    if ((Test-Path "$out\notes.txt") -and (Get-Content "$out\notes.txt" -Tail 1) -eq 'done') { Say "$($w[0]) is there already"; continue }
    if ($w[1] -eq 'sword') { $more = @('-storeMode', 'sword', '-storeSeed', $w[2], '-storeFrom', $w[3], '-storeTo', $w[4]); $rest = 5 }
    else {
        $more = @('-storeMode', 'rush', '-storeFrom', $w[4], '-storeTo', $w[5], '-botMatch', 'pawnrush', '-botMatches', '1', '-botSeed', $w[3], '-botTeamSize', '6', '-botBrain', 'route', '-botHostBench', "$([int][double]$w[5] + 25)",
                  '-botMaxMatchSeconds', '900', '-botWayPartial', '-botRecord', '0', '-noPlayRecord', '-botOut', "`"$out`"", '-botPilot', $w[2], '-botFrame', '60'); $rest = 6
    }
    if ($w.Count -gt $rest) { $more += $w[$rest..($w.Count - 1)] }
    $more += @('-storeSize', $Size)
    for ($try = 1; $try -le 3; $try++) {
        WaitFree
        Run $out $more $Minutes
        if ((Test-Path "$out\notes.txt") -and (Get-Content "$out\notes.txt" -Tail 1) -eq 'done') { break }
        if (-not $script:stopped) { break }
        Remove-Item "$out\*" -Recurse -Force
    }
    if (@(Get-ChildItem $out -Filter 'small_*.jpg').Count) { try { Sheets $out $w[0] } catch { Say "no sheets: $_" } }
    Get-Content "$out\notes.txt" | ForEach-Object { "    $_" }
}
Say 'all jobs done'
