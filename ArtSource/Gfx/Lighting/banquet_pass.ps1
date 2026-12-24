# The grand banquet hall's lighting compared in pictures: puts one version's files into the Unity copy, runs GfxShots there,
# or puts the copy back. Every file it changes is saved first, with what git called it, and "back" restores exactly those.
#   powershell -NoProfile -ExecutionPolicy Bypass -File banquet_pass.ps1 -Run put|shots|time|state|back -Version none|current|new [-Tune "a:..."] [-Spots "enter,table"]
param(
    [Parameter(Mandatory = $true)][ValidateSet('put', 'shots', 'time', 'state', 'back')][string]$Run,
    [ValidateSet('none', 'current', 'new')][string]$Version = 'new',
    [string]$Commit = 'FETCH_HEAD',
    [string]$Tag = '',
    [string]$Tune = '',
    [string]$Spots = 'enter,serve,table,waltz,dais,stage,fountain,loft,beam,exit,back,before,after,top',
    [int]$Width = 1600, [int]$Height = 900, [int]$Minutes = 25
)
$ErrorActionPreference = 'Stop'
$copy = 'C:\cf-pr5\ChessFight'
$here = 'C:\Users\trews\OneDrive\Desktop\chess5555\ChessFight\Logs\banquet_light'
$saved = Join-Path $here 'saved'
$list = Join-Path $here 'changed.txt'
$rig = 'Assets/Scripts/PawnRush/GfxMapLights.cs'
New-Item -ItemType Directory -Force -Path $here, $saved | Out-Null
if (-not $Tag) { $Tag = $Version }

function Free { [math]::Round((Get-PSDrive C).Free / 1GB, 2) }
function Say([string]$t) { $line = (Get-Date -Format 'HH:mm:ss') + ' ' + $t; Write-Host $line; Add-Content -LiteralPath (Join-Path $here 'pass.txt') -Value $line -Encoding UTF8 }
function On-Copy { @(Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" -ErrorAction SilentlyContinue | Where-Object { $_.CommandLine -match 'cf-pr5' }) }
function Guard { if (@(On-Copy).Count -gt 0) { throw 'A Unity is open on the copy.' }; if ((Free) -lt 4) { throw ('Only ' + (Free) + ' GB free on C:') } }

# One file of a commit written into the copy (the raw words, LFS files through git's own filter), its old self kept once.
function Lay([string]$from, [string]$file) {
    $to = Join-Path $copy ($file -replace '/', '\')
    $known = @(); if (Test-Path -LiteralPath $list) { $known = @(Get-Content -LiteralPath $list -Encoding UTF8) }
    if ($known -notcontains $file) {
        if (Test-Path -LiteralPath $to) {
            $keep = Join-Path $saved ($file -replace '/', '\')
            New-Item -ItemType Directory -Force -Path (Split-Path $keep -Parent) | Out-Null
            Copy-Item -LiteralPath $to -Destination $keep -Force
        }
        Add-Content -LiteralPath $list -Value $file -Encoding UTF8
    }
    New-Item -ItemType Directory -Force -Path (Split-Path $to -Parent) | Out-Null
    & cmd /c ('git -C "' + $copy + '" cat-file --filters "' + $from + ':' + $file + '" > "' + $to + '"')
    if ($LASTEXITCODE -ne 0) { throw ('could not write ' + $file) }
}

function Shoot([string]$name, [string[]]$more) {
    Guard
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
    if (-not $p.WaitForExit($Minutes * 60000)) { & taskkill.exe /PID $p.Id /T /F | Out-Null; Say ('took over ' + $Minutes + ' minutes: ended our own process ' + $p.Id); return }
    Say ('unity ' + $name + ' done, exit ' + $p.ExitCode + ', ' + [int]((Get-Date) - $began).TotalSeconds + ' s, C: ' + (Free) + ' GB free')
    Select-String -LiteralPath $log -Pattern 'error CS\d+|^(\w+)?Exception:|Shader error|\[GfxShots\] gave up' | Select-Object -First 20 | ForEach-Object { $_.Line.Trim() } | Select-Object -Unique | ForEach-Object { Say ('  LOG ' + $_) }
    Get-ChildItem -LiteralPath $out -Filter ('notes_' + $Tag + '.txt') | ForEach-Object { Get-Content -LiteralPath $_.FullName -Encoding UTF8 | Select-Object -Last 14 }
}

switch ($Run) {
    'state' { Say ('copy at ' + (& git -C $copy rev-parse --short HEAD) + ', C: ' + (Free) + ' GB, Unity on it: ' + @(On-Copy).Count); & git -C $copy status --short | Select-Object -First 30 }
    'put' {
        Guard
        $top = (& git -C $copy rev-parse $Commit).Trim()
        # The whole difference to the lighting branch once, then only the version's own rig file.
        foreach ($file in @(& git -C $copy -c core.quotepath=false diff --name-only --diff-filter=AM HEAD $top -- Assets/Scripts Assets/Resources Packages ProjectSettings)) { Lay $top $file }
        if ($Version -ne 'new') {
            $base = if ($Version -eq 'none') { '57d9f8b3' } else { '11a4771f' }
            Lay $base $rig
        }
        Say ('version ' + $Version + ' is in, from ' + $top.Substring(0, 8) + '; files changed so far: ' + @(Get-Content -LiteralPath $list).Count)
    }
    'shots' { Shoot $Tag @() }
    'time' { Shoot ('time_' + $Tag) @('-gfxTime', '60'); Get-ChildItem -LiteralPath (Join-Path $here ('shots\time_' + $Tag)) -Filter 'times_*.csv' | ForEach-Object { Get-Content -LiteralPath $_.FullName } }
    'back' {
        if (@(On-Copy).Count -gt 0) { throw 'A Unity is open on the copy.' }
        foreach ($file in @(Get-Content -LiteralPath $list -Encoding UTF8)) {
            $to = Join-Path $copy ($file -replace '/', '\'); $keep = Join-Path $saved ($file -replace '/', '\')
            if (Test-Path -LiteralPath $keep) { Copy-Item -LiteralPath $keep -Destination $to -Force }
            elseif (Test-Path -LiteralPath $to) { Remove-Item -LiteralPath $to -Force }
        }
        Move-Item -LiteralPath $list -Destination (Join-Path $here ('changed_' + (Get-Date -Format 'HHmmss') + '.txt'))
        Say ('the copy is back, HEAD ' + (& git -C $copy rev-parse --short HEAD)); & git -C $copy status --short | Select-Object -First 30
    }
}
