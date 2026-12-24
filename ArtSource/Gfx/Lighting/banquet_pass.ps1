# The grand banquet hall's lighting compared in pictures: puts one version into the shared Unity copy, runs GfxShots there,
# and puts the copy back the way it was found (its branch and its own uncommitted files).
#   powershell -NoProfile -ExecutionPolicy Bypass -File banquet_pass.ps1 -Run <what> [-Version none|current|new] [-Tag name]
#     state   what the copy is on, what is free, whether a Unity is open on it
#     put     the version into the copy: none (before the lighting), current (the one in the review build), new (this branch)
#     shots   pictures of what is in now       [-Tune "a:GrandBanquetHall.WashScale=0;b:..."] [-Spots enter,table]
#             -Tune parts: the light as it is (a), then in a straight grade all of it (k) and each part of it alone
#     time    what a frame costs with it       (60 frames at each spot, waited out on the GPU)
#     film    a run through the hall with it   (30 pictures a second; an MP4 too where -Ffmpeg or the path has one)
#     mix     every look of one shots run (its -Tag and -Tune again), small, on a few big sheets: to add lights up elsewhere
#     jpg     every picture as a JPG, a sheet of all the spots for each version (and look) and a page of them all, for
#             looking at elsewhere
#     back    the copy as it was found
param(
    [Parameter(Mandatory = $true)][ValidateSet('state', 'put', 'shots', 'time', 'film', 'mix', 'jpg', 'back')][string]$Run,
    [ValidateSet('none', 'current', 'new')][string]$Version = 'new',
    [string]$Tag = '',
    [string]$Tune = '',
    [string]$Spots = 'enter,passage,serve,table,waltz,dais,stage,fountain,loft,beam,exit,back,before,after,far,beyond,top,wide',
    [int]$Width = 1600, [int]$Height = 900, [int]$Minutes = 25,
    [string]$Ffmpeg = 'ffmpeg'
)
$ErrorActionPreference = 'Stop'
try { [Console]::OutputEncoding = [System.Text.Encoding]::UTF8 } catch { }
$copy = 'C:\cf-pr5\ChessFight'
$here = 'C:\Users\trews\OneDrive\Desktop\chess5555\ChessFight\Logs\banquet_light'
$branch = 'claude/project-thread-8ltvj4'
$saved = Join-Path $here 'saved'
$found = Join-Path $here 'found.txt'
$tool = 'Assets/Scripts/PawnRushEditor/GfxShots.cs'
$order = 'enter,passage,serve,table,waltz,dais,stage,fountain,loft,beam,exit,back,before,after,far,beyond,top,wide'
New-Item -ItemType Directory -Force -Path $here, $saved | Out-Null
if (-not $Tag) { $Tag = $Version }
if ($Tune -eq 'parts') {
    # The straight grade: one stop down, no contrast, no added colour, no bloom (GameGrade.CourseColour mixes the looks' own
    # with the outdoors'). Of the sun a trace stays on, so the floors are as with it.
    $straight = 'Exposure=-1.857', 'Contrast=-59.5', 'Saturation=-45', 'BloomIntensity=0'
    $dark = @{ Indoor = '0'; SideScale = '0'; MorningSun = '.002'; PlanScale = '0'; FixtureBoost = '0' }
    $parts = @([pscustomobject]@{ Name = 'z'; On = @{} }, [pscustomobject]@{ Name = 'amb'; On = @{ Indoor = '1' } })
    foreach ($i in 0..4) { $parts += [pscustomobject]@{ Name = "s$i"; On = @{ SideScale = '1'; Sides = ((0..4 | ForEach-Object { [int]($_ -eq $i) }) -join '|') } } }
    $parts += [pscustomobject]@{ Name = 'u'; On = @{ MorningSun = '2'; MorningSky = '1' } }, [pscustomobject]@{ Name = 'p'; On = @{ MorningSun = '2'; MorningSky = '0' } }, [pscustomobject]@{ Name = 'fix'; On = @{ FixtureBoost = '1' } }
    $lines = @('door', 'Morning through'), @('screen', 'The first screen'), @('crown', 'Great chandelier over'), @('vault', 'Great chandelier on'), @('orch', 'Orchestra'), @('gal', 'King'), @('chk', 'Chocolate key'), @('che', 'Chocolate edge'), @('tab', 'Sun given back'), @('arch', 'The royal balcony'), @('sco', 'Sconce')
    foreach ($line in $lines) { $parts += [pscustomobject]@{ Name = $line[0]; On = @{ PlanScale = '1'; only = $line[1] } } }
    $made = @('a:', ('k:' + (($straight | ForEach-Object { 'GrandBanquetHall.' + $_ }) -join ',')))
    foreach ($part in $parts) {
        $keys = @{} + $dark
        foreach ($k in @($part.On.Keys)) { $keys[$k] = $part.On[$k] }
        $made += $part.Name + ':' + ((@($straight) + @($keys.Keys | Sort-Object | ForEach-Object { $_ + '=' + $keys[$_] }) | ForEach-Object { 'GrandBanquetHall.' + $_ }) -join ',')
    }
    $Tune = $made -join ';'
}

function Free { [math]::Round((Get-PSDrive C).Free / 1GB, 2) }
function Say([string]$t) { $line = (Get-Date -Format 'HH:mm:ss') + ' ' + $t; Write-Host $line; Add-Content -LiteralPath (Join-Path $here 'pass.txt') -Value $line -Encoding UTF8 }
function On-Copy { @(Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" -ErrorAction SilentlyContinue | Where-Object { $_.CommandLine -match 'cf-pr5' }) }
function Guard([double]$need) { if (@(On-Copy).Count -gt 0) { throw 'A Unity is open on the copy.' }; if ((Free) -lt $need) { throw ('Only ' + (Free) + ' GB free on C:') } }
function Git-Copy { $ErrorActionPreference = 'Continue'; & git -C $copy -c gc.auto=0 -c maintenance.auto=false -c core.quotepath=false -c advice.detachedHead=false @args; if ($LASTEXITCODE -ne 0) { throw ('git ' + ($args -join ' ') + ' failed') } }
function Status { @(Git-Copy status --porcelain --untracked-files=all | ForEach-Object { [string]$_ }) }
function In-Copy([string]$file) { Join-Path $copy ($file -replace '/', '\') }
function Keep([string]$file, [string]$folder) {
    $to = Join-Path $folder ($file -replace '/', '\')
    New-Item -ItemType Directory -Force -Path (Split-Path $to -Parent) | Out-Null
    Copy-Item -LiteralPath (In-Copy $file) -Destination $to -Force
    if ((Get-FileHash -LiteralPath (In-Copy $file)).Hash -ne (Get-FileHash -LiteralPath $to).Hash) { throw ('the copy of ' + $file + ' is not the same') }
}

# What is not committed in the copy, out of the way: kept in a folder first, checked, and only then taken out.
function Aside([string]$folder) {
    foreach ($line in (Status)) {
        $file = $line.Substring(3).Trim('"')
        if ($line.Substring(0, 2) -match 'D') { Git-Copy checkout '--' $file; Say ('  back in: ' + $file); continue }
        Keep $file $folder
        if ($line.StartsWith('??')) { Remove-Item -LiteralPath (In-Copy $file) -Force } else { Git-Copy checkout '--' $file }
        Say ('  kept aside: ' + $line)
    }
    $temporary = In-Copy 'Assets/_TempRec'
    if ((Test-Path -LiteralPath $temporary) -and @(Get-ChildItem -LiteralPath $temporary -Recurse -File).Count -eq 0) { Remove-Item -LiteralPath $temporary -Recurse -Force }
}

function Unity([string]$name, [string[]]$more) {
    Guard 4
    $exe = @('C:\Program Files\Unity\Hub\Editor\6000.3.11f1\Editor\Unity.exe', 'D:\Unity\Hub\Editor\6000.3.11f1\Editor\Unity.exe', 'D:\Unity\6000.3.11f1\Editor\Unity.exe') | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    if (-not $exe) { throw 'Unity 6000.3.11f1 was not found.' }
    $out = Join-Path $here ('shots\' + $name)
    New-Item -ItemType Directory -Force -Path $out | Out-Null
    $log = Join-Path $here ('unity_' + $name + '.log')
    $arguments = @('-batchmode', '-projectPath', ('"' + $copy + '"'), '-executeMethod', 'ChessFight.PawnRush.Editor.GfxShots.Run', '-logFile', ('"' + $log + '"'),
        '-gfxOut', ('"' + $out + '"'), '-gfxTag', $Tag, '-gfxSections', 'Mid_2-4_GrandBanquetHall', '-gfxWidth', $Width, '-gfxHeight', $Height, '-gfxMsaa', '4', '-gfxSpots', ('"' + $Spots + '"')) + $more
    if ($Tune) { $arguments += @('-gfxTune', ('"' + $Tune + '"')) }
    $began = Get-Date
    Say ('unity ' + $name + ' starts, C: ' + (Free) + ' GB free')
    $p = Start-Process -FilePath $exe -ArgumentList $arguments -PassThru -WindowStyle Hidden
    $null = $p.Handle
    # Our own process only: ended when it takes too long or the disk runs low.
    while (-not $p.WaitForExit(5000)) {
        $late = ((Get-Date) - $began).TotalMinutes -gt $Minutes
        if ($late -or (Free) -lt 3.5) { & taskkill.exe /PID $p.Id /T /F | Out-Null; Say ('ended our own process ' + $p.Id + ', late: ' + $late + ', C: ' + (Free) + ' GB free'); return }
    }
    Say ('unity ' + $name + ' done, exit ' + $p.ExitCode + ', ' + [int]((Get-Date) - $began).TotalSeconds + ' s, C: ' + (Free) + ' GB free')
    Select-String -LiteralPath $log -Pattern 'error CS\d+|^(\w+)?Exception:|Shader error|\[GfxShots\] gave up' | ForEach-Object { $_.Line.Trim() } | Select-Object -Unique -First 20 | ForEach-Object { Say ('  LOG ' + $_) }
    Get-ChildItem -LiteralPath $out -Filter ('notes_' + $Tag + '.txt') | ForEach-Object { Get-Content -LiteralPath $_.FullName -Encoding UTF8 | Select-Object -Last 14 }
}

switch ($Run) {
    'state' { Say ('copy at ' + (Git-Copy rev-parse --short HEAD) + ', C: ' + (Free) + ' GB, Unity on it: ' + @(On-Copy).Count); Status | Select-Object -First 30 }
    'put' {
        $first = -not (Test-Path -LiteralPath $found)
        Guard $(if ($first) { 6 } else { 4 })
        Git-Copy fetch --no-auto-maintenance origin $branch
        $top = (Git-Copy rev-parse FETCH_HEAD).Trim()
        if ($first) {
            # How the copy was found: its branch, its commit and its own changes, written down before anything moves.
            Set-Content -LiteralPath $found -Value (@((Git-Copy symbolic-ref --short HEAD), (Git-Copy rev-parse HEAD)) + @(Status)) -Encoding UTF8
            Aside $saved
        }
        else { Git-Copy reset --quiet; Aside (Join-Path $here ('extra\' + (Get-Date -Format 'HHmmss'))) }
        $at = switch ($Version) { 'none' { '57d9f8b3' } 'current' { '11a4771f' } default { $top } }
        Git-Copy switch --detach $at
        # The same picture spots for every version.
        if ($Version -ne 'new') { Git-Copy checkout $top '--' $tool }
        Say ('version ' + $Version + ' is in: ' + (Git-Copy log -1 '--format=%h %s') + ', C: ' + (Free) + ' GB free')
    }
    'shots' { Unity $Tag @() }
    'time' { Unity ('time_' + $Tag) @('-gfxTime', '60'); Get-ChildItem -LiteralPath (Join-Path $here ('shots\time_' + $Tag)) -Filter 'times_*.csv' | ForEach-Object { Get-Content -LiteralPath $_.FullName } }
    'film' {
        $Spots = 'none'
        if (-not $PSBoundParameters.ContainsKey('Width')) { $Width = 1280; $Height = 720 }
        Unity ('film_' + $Tag) @('-gfxFilm', '30')
        $frames = Join-Path $here ('shots\film_' + $Tag + '\film_' + $Tag)
        Say ('' + @(Get-ChildItem -LiteralPath $frames -Filter '*.jpg').Count + ' frames in ' + $frames)
        $tool = Get-Command $Ffmpeg -ErrorAction SilentlyContinue
        if ($tool) {
            $to = Join-Path $here 'jpg'
            New-Item -ItemType Directory -Force -Path $to | Out-Null
            $ErrorActionPreference = 'Continue'
            & $tool.Source -y -loglevel error -framerate 30 -i (Join-Path $frames '%04d.jpg') -c:v libx264 -crf 18 -pix_fmt yuv420p (Join-Path $to ('film_' + $Tag + '.mp4'))
            $ErrorActionPreference = 'Stop'
            Say ('film_' + $Tag + '.mp4, ffmpeg said ' + $LASTEXITCODE)
        }
        else { Say 'no ffmpeg here: the frames only' }
    }
    'mix' {
        # Tiles with no gap and no writing, spot by spot, each spot's looks in -Tune's order; mix_<tag>.txt says which is which.
        Add-Type -AssemblyName System.Drawing
        $to = Join-Path $here 'jpg'
        New-Item -ItemType Directory -Force -Path $to | Out-Null
        $codec = [System.Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object { $_.MimeType -eq 'image/jpeg' }
        $quality = New-Object System.Drawing.Imaging.EncoderParameters 1
        $quality.Param[0] = New-Object System.Drawing.Imaging.EncoderParameter ([System.Drawing.Imaging.Encoder]::Quality), 95L
        $looks = @($Tune -split ';' | ForEach-Object { ($_ -split ':')[0].Trim() } | Where-Object { $_ })
        $tiles = @(foreach ($spot in ($order -split ',')) { foreach ($look in $looks) {
            $png = Join-Path $here ('shots\' + $Tag + '\2-4_GrandBanquetHall_' + $spot + '_' + $Tag + '_' + $look + '.png')
            if (Test-Path -LiteralPath $png) { [pscustomobject]@{ Spot = $spot; Look = $look; File = $png } }
        } })
        $w = 480; $h = 270; $across = 8; $down = 6
        $list = @("$w $h $across $down")
        for ($n = 0; $n * $across * $down -lt $tiles.Count; $n++) {
            $sheet = New-Object System.Drawing.Bitmap ($across * $w), ($down * $h), ([System.Drawing.Imaging.PixelFormat]::Format24bppRgb)
            $draw = [System.Drawing.Graphics]::FromImage($sheet)
            $draw.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
            $draw.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
            for ($i = 0; $i -lt $across * $down -and $n * $across * $down + $i -lt $tiles.Count; $i++) {
                $tile = $tiles[$n * $across * $down + $i]
                $image = [System.Drawing.Image]::FromFile($tile.File)
                try { $draw.DrawImage($image, (New-Object System.Drawing.Rectangle (($i % $across) * $w), ([int][math]::Floor($i / $across) * $h), $w, $h)) } finally { $image.Dispose() }
                $list += "$n $i $($tile.Spot) $($tile.Look)"
            }
            $draw.Dispose()
            try { $sheet.Save((Join-Path $to ('mix_' + $Tag + '_' + $n + '.jpg')), $codec, $quality) } finally { $sheet.Dispose() }
        }
        Set-Content -LiteralPath (Join-Path $to ('mix_' + $Tag + '.txt')) -Value $list -Encoding UTF8
        Say ('' + $tiles.Count + ' tiles on ' + $n + ' sheets, mix_' + $Tag + ' in ' + $to)
    }
    'jpg' {
        Add-Type -AssemblyName System.Drawing
        $to = Join-Path $here 'jpg'
        New-Item -ItemType Directory -Force -Path $to | Out-Null
        $codec = [System.Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object { $_.MimeType -eq 'image/jpeg' }
        $quality = New-Object System.Drawing.Imaging.EncoderParameters 1
        $quality.Param[0] = New-Object System.Drawing.Imaging.EncoderParameter ([System.Drawing.Imaging.Encoder]::Quality), 90L
        foreach ($png in @(Get-ChildItem -LiteralPath (Join-Path $here 'shots') -Recurse -Filter '*.png')) {
            $jpg = Join-Path $to ($png.BaseName + '.jpg')
            if ((Test-Path -LiteralPath $jpg) -and (Get-Item -LiteralPath $jpg).LastWriteTime -ge $png.LastWriteTime) { continue }
            $image = [System.Drawing.Image]::FromFile($png.FullName)
            try { $image.Save($jpg, $codec, $quality) } finally { $image.Dispose() }
        }
        Get-ChildItem -LiteralPath (Join-Path $here 'shots') -Recurse -File | Where-Object { $_.Name -match '^(notes|times)_|^film_.*\.csv$' } | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $to -Force }
        # A sheet for each version (and look): every spot small, three across, its name in the corner.
        $small = New-Object System.Drawing.Size 640, 360
        $font = New-Object System.Drawing.Font 'Arial', 16
        foreach ($set in @(Get-ChildItem -LiteralPath $to -Filter '2-4_*.jpg' | Group-Object { $_.BaseName -replace '^2-4_GrandBanquetHall_[a-z]+_', '' })) {
            $files = @($set.Group | Sort-Object { [array]::IndexOf(($order -split ','), ($_.BaseName -replace '^2-4_GrandBanquetHall_([a-z]+)_.*$', '$1')) })
            $rows = [int][math]::Ceiling($files.Count / 3)
            $sheet = New-Object System.Drawing.Bitmap (3 * $small.Width), ($rows * $small.Height)
            $draw = [System.Drawing.Graphics]::FromImage($sheet)
            $draw.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
            for ($i = 0; $i -lt $files.Count; $i++) {
                $x = ($i % 3) * $small.Width; $y = [int][math]::Floor($i / 3) * $small.Height
                $image = [System.Drawing.Image]::FromFile($files[$i].FullName)
                try { $draw.DrawImage($image, $x, $y, $small.Width, $small.Height) } finally { $image.Dispose() }
                $draw.DrawString(($files[$i].BaseName -replace '^2-4_GrandBanquetHall_', ''), $font, [System.Drawing.Brushes]::Yellow, ($x + 6), ($y + 4))
            }
            $draw.Dispose()
            try { $sheet.Save((Join-Path $to ('sheet_' + $set.Name + '.jpg')), $codec, $quality) } finally { $sheet.Dispose() }
        }
        $names = @(Get-ChildItem -LiteralPath $to -Filter '*.jpg' | Sort-Object Name | ForEach-Object { $_.Name })
        $page = '<!DOCTYPE html><html lang="ko"><head><meta charset="utf-8"><title>Banquet hall light</title><style>body{margin:16px;font:14px sans-serif}figure{display:inline-block;margin:4px;width:31%}img{width:100%}</style></head><body>' +
            (($names | ForEach-Object { '<figure><img loading="lazy" src="' + $_ + '" alt="' + $_ + '"><figcaption>' + $_ + '</figcaption></figure>' }) -join "`n") + '</body></html>'
        [System.IO.File]::WriteAllText((Join-Path $to 'index.html'), $page, (New-Object System.Text.UTF8Encoding $false))
        Say ('' + $names.Count + ' pictures in ' + $to)
    }
    'back' {
        if (@(On-Copy).Count -gt 0) { throw 'A Unity is open on the copy.' }
        if (-not (Test-Path -LiteralPath $found)) { throw 'The copy was not changed by this script.' }
        $lines = @(Get-Content -LiteralPath $found -Encoding UTF8)
        # What the version's own files became meanwhile (Unity writes some of them) goes aside, not away.
        Git-Copy reset --quiet
        Aside (Join-Path $here ('extra\' + (Get-Date -Format 'HHmmss')))
        Git-Copy switch $lines[0]
        if ((Git-Copy rev-parse HEAD).Trim() -ne $lines[1]) { Say ('NOTE: ' + $lines[0] + ' has moved since: it was ' + $lines[1]) }
        foreach ($keep in @(Get-ChildItem -LiteralPath $saved -Recurse -File)) {
            $file = $keep.FullName.Substring($saved.Length + 1)
            $to = Join-Path $copy $file
            New-Item -ItemType Directory -Force -Path (Split-Path $to -Parent) | Out-Null
            Copy-Item -LiteralPath $keep.FullName -Destination $to -Force
        }
        $same = -not (Compare-Object @($lines | Select-Object -Skip 2) @(Status))
        Move-Item -LiteralPath $found -Destination (Join-Path $here ('found_' + (Get-Date -Format 'HHmmss') + '.txt'))
        Say ('the copy is back on ' + $lines[0] + ' at ' + (Git-Copy rev-parse --short HEAD) + ', its own changes the same: ' + $same); Status
    }
}
