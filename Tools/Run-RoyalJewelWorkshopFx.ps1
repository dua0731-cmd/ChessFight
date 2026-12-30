param(
    [string]$Copy = 'C:\유니티\ChessFight_TestCopy',
    [string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor',
    [switch]$Claws,
    [switch]$Rest,
    [switch]$Look,
    [switch]$Gems,
    [switch]$Places,
    [switch]$Sounds,
    [switch]$LightSounds,
    [switch]$SignSounds,
    [switch]$RideView,
    [switch]$RideOnce,
    [switch]$CauseView,
    [switch]$Falls,
    [string[]]$Leave = @(),
    [int]$WaitMinutes = 60,
    [string]$Out = ''
)
# R1123 12-22: the royal jewel workshop's claws that pick players and every device's warning and effects
# (RoyalJewelWorkshopFxCheck.RunBatch) in Play on a copy of this project, so the Editor can keep the original open.
# -Claws / -Rest / -Look: only the claws / only the other devices / only the solved water and the lights.
# -Gems (12-25): the loose stones on the sieves and the yard's bins (only with this switch). -Places (12-25): pictures of the saw at the
# east wall, of the lights where they leave the ceiling and of the claws' pit (only with this switch). -Out <folder>: the report and the pictures copied there.
# -Sounds (12-26): the sounds, counted and timed (only with this switch); -LightSounds: of them sign 2's only (the lights); -SignSounds: signs 3 to 7 and the room's.
# -RideOnce (12-27): a light ridden to its end does not take the same pawn again (only with this switch).
# -CauseView (12-27): the claws' causeway through the game's camera, before and now, and the crane's height (only with this switch).
# -RideView (12-27): a ride on its rider's own screen, with pictures (only with this switch).
# Results: <copy>/Logs/RoyalJewelWorkshopFx. Not a play test with people and not online.
#   ./Tools/Run-RoyalJewelWorkshopFx.ps1 -Claws -Out C:/somewhere
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
# 12-22 (several sessions, one copy): one run at a time from bringing the copy up to date to copying the results out - Unity's
# own lock only covers Unity itself. -Out <folder>: this run's reports, pictures and log copied there before the next run may
# overwrite them. Other programs' runs wait here (up to -WaitMinutes).
$turn = New-Object System.Threading.Mutex($false, ('ChessFightCheck_' + ($Copy.ToLowerInvariant() -replace '[^0-9a-z]', '_')))
try { $mine = $turn.WaitOne([TimeSpan]::FromMinutes($WaitMinutes)) } catch [System.Threading.AbandonedMutexException] { $mine = $true }
if (!$mine) { throw "Another check still has its turn on $Copy after $WaitMinutes minutes." }
$lock = Join-Path $Copy 'Temp/UnityLockfile'
$until = (Get-Date).AddMinutes($WaitMinutes)
# 12-27: another check that does not take turns by the name above can still step in between the look and the start: then the
# files do not go over, or Unity quits at once. Waited for and tried again, not reported as this check's failure.
for ($go = 1; ; $go++) {
while (Test-Path -LiteralPath $lock) {
    try { [System.IO.File]::Open($lock, 'Open', 'ReadWrite', 'None').Dispose(); break }
    catch {
        if ((Get-Date) -gt $until) { throw "A Unity is still open on the copy ($lock is locked) after $WaitMinutes minutes." }
        Write-Host "The copy is in use by another check ($lock is locked): waiting..."
        Start-Sleep -Seconds 30
    }
}
# ... and its Unity gone altogether: one still closing (its lock already let go) made the next quit at once, with no report.
# (12-27: nor another check's robocopy into the copy - not every script takes turns by the name above, and two at once failed both.)
while (@(Get-CimInstance Win32_Process -Filter "Name='Unity.exe' OR Name='Robocopy.exe'" | Where-Object { $_.CommandLine -and $_.CommandLine.Contains($Copy) }).Count -gt 0) {
    if ((Get-Date) -gt $until) { throw "A Unity or a robocopy still runs on the copy after $WaitMinutes minutes." }
    Start-Sleep -Seconds 3
}
$skipDirs = @('.git', 'Temp', 'Logs', 'obj', '.vs', '.vscode')
# The player builds and play logs (over 13 GB on one PC, 12-22) are not part of the check: neither copied nor purged there.
$skipDirs += @((Join-Path $root 'Builds'), (Join-Path $Copy 'Builds'))
$skipFiles = @('*.csproj', '*.sln', '*.slnx') + $Leave
if (!(Test-Path -LiteralPath (Join-Path $Copy 'Library'))) {
    Write-Host "Making the copy (first time, with the Library): $Copy"
    robocopy $root $Copy /MIR /XD @skipDirs /XF @skipFiles /R:1 /W:1 /MT:16 /NP /NFL /NDL | Out-Null
} else {
    Write-Host "Bringing the copy up to date: $Copy"
    robocopy $root $Copy /MIR /XD @($skipDirs + 'Library') /XF @skipFiles /R:3 /W:2 /MT:16 /NP /NFL /NDL | Tee-Object -Variable said | Out-Null
}
if ($LASTEXITCODE -ge 8) {
    # (which file, and why: a line with the error number, its words on the next)
    $why = ($said | Where-Object { $_ -match '\(0x[0-9A-Fa-f]{8}\)' } | Select-Object -Unique -First 6) -join "`n"
    if ($go -lt 8) { Write-Host "The copy was in use while the files went over (robocopy $LASTEXITCODE): again...`n$why"; Start-Sleep -Seconds 20; continue }
    throw "robocopy failed ($LASTEXITCODE)`n$why"
}
# Left out: robocopy does not purge what it excludes, so take an older copy of them out of the copy's Assets.
foreach ($pattern in $Leave) {
    Get-ChildItem -LiteralPath (Join-Path $Copy 'Assets') -Recurse -File -Filter $pattern -ErrorAction SilentlyContinue |
        ForEach-Object { Write-Host "Left out of the copy: $($_.FullName)"; Remove-Item -LiteralPath $_.FullName }
}
# PITFALLS #53: a Library copied from the real project keeps that editor's process files.
foreach ($f in 'ilpp.pid', 'EditorInstance.json', 'ArtifactDB-lock', 'SourceAssetDB-lock') {
    Remove-Item -LiteralPath (Join-Path $Copy "Library/$f") -ErrorAction SilentlyContinue
}
$logs = Join-Path $Copy 'Logs'
New-Item -ItemType Directory -Path $logs -Force | Out-Null
$unityLog = Join-Path $logs 'royaljewelworkshop_fx_unity.log'
$arguments = @('-batchmode', '-projectPath', "`"$Copy`"", '-executeMethod', 'ChessFight.PawnRush.Editor.RoyalJewelWorkshopFxCheck.RunBatch', '-logFile', "`"$unityLog`"")
if ($Claws -or $Rest -or $Look -or $Gems -or $Places -or $Sounds -or $LightSounds -or $SignSounds -or $RideView -or $RideOnce -or $CauseView -or $Falls) {
    if (!$Claws) { $arguments += '-jwNoClaws' }
    if (!$Rest) { $arguments += '-jwNoRest' }
    if (!$Look) { $arguments += '-jwNoLook' }
    if ($Gems) { $arguments += '-jwGems' }
    if ($Places) { $arguments += '-jwPlaces' }
    if ($Sounds -or $LightSounds -or $SignSounds) { $arguments += '-jwSounds' }
    if ($LightSounds) { $arguments += '-jwLightSounds' }
    if ($SignSounds) { $arguments += '-jwSignSounds' }
    if ($RideView) { $arguments += '-jwRideView' }
    if ($RideOnce) { $arguments += '-jwRideOnce' }
    if ($CauseView) { $arguments += '-jwCauseView' }
    if ($Falls) { $arguments += '-jwFalls' }
}
$started = Get-Date
# (not -Wait: that waits for every program Unity started as well)
$unity = Start-Process -FilePath (Join-Path $UnityEditor 'Unity.exe') -ArgumentList $arguments -PassThru
$null = $unity.Handle      # kept, or ExitCode reads empty
$unity.WaitForExit()
if ($go -lt 8 -and ((Get-Date) - $started).TotalSeconds -lt 15) { Write-Host 'Another Unity took the copy first: again...'; Start-Sleep -Seconds 20; continue }
break
}
$results = Join-Path $logs 'RoyalJewelWorkshopFx'
$report = Join-Path $results 'fx.txt'
if ((Test-Path -LiteralPath $report) -and (Get-Item -LiteralPath $report).LastWriteTime -ge $started) {
    Get-Content -LiteralPath $report -Encoding UTF8
} else {
    Write-Host 'No report from this run; the compile errors and the end of Unity''s log:'
    if (Test-Path -LiteralPath $unityLog) {
        Get-Content -LiteralPath $unityLog -Encoding UTF8 | Select-String 'error CS' | Select-Object -First 20 -Unique
        Get-Content -LiteralPath $unityLog -Tail 15 -Encoding UTF8
    }
}
if ($Out) {
    New-Item -ItemType Directory -Path $Out -Force | Out-Null
    Get-ChildItem -LiteralPath $results -File -ErrorAction SilentlyContinue | Where-Object { $_.LastWriteTime -ge $started } | Copy-Item -Destination $Out -Force
    Copy-Item -LiteralPath $unityLog -Destination $Out -Force -ErrorAction SilentlyContinue
}
$turn.ReleaseMutex()
Write-Host ("Unity exit code $($unity.ExitCode), " + [int]((Get-Date) - $started).TotalSeconds + " s")
exit $unity.ExitCode
