param(
    [string]$Copy = 'C:\유니티\ChessFight_TestCopy',
    [string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor',
    [ValidateSet('', 'pond', 'menagerie')][string]$Map = '',
    [string]$Poses = '',
    [string]$Near = '',
    [string]$Size = '',
    [switch]$NoSweep,
    [switch]$Walk,
    [switch]$Committed,
    [switch]$Real,
    [switch]$KeepProbes,
    [int]$Blades = 0,
    [string[]]$Leave = @(),
    [int]$WaitMinutes = 60,
    [string]$Out = ''
)
# R1120 / R1121 12-23: finds what bursts into a white ball on screen (PawnRushGlareCheck.RunBatch) in Play on a copy of this
# project, so the Editor can keep the original open: NaN, infinite and far too bright pixels of the colour before post
# processing along the ice pond's and the menagerie's way, and who draws them. -Map pond | menagerie: only that one.
# -Near map,x0,z0,x1,z1,yaw0,yaw1,seconds: views by chance round one place. -NoSweep: not the whole way, only those asked for.
# -Blades <seconds>: the menagerie's hill grass by itself (the same frame with and without it).
# -KeepProbes: the pond's reflection probe stays for the menagerie, as when the course test goes from one to the other.
# -Real: the course test itself with its own pawn, camera and skills, as the user plays it.
# -Committed: in the copy only, Assets as last committed (this check aside), to see whether work not committed yet matters.
# -Size 3840x2160: the picture's size (1600 x 900 unless given).
# -Walk (with -KeepProbes): the pond only walked, its reflection probes laid by the game's rule and kept for the menagerie.
# -Poses <poses.txt of an earlier run>: the same views again (same_*.jpg), for before and after. -Out <folder>: the report
# and the pictures copied there. Results: <copy>/Logs/PawnRushGlare. Not a play test with people.
#   ./Tools/Run-PawnRushGlare.ps1 -Map pond -Out C:/somewhere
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
while (Test-Path -LiteralPath $lock) {
    try { [System.IO.File]::Open($lock, 'Open', 'ReadWrite', 'None').Dispose(); break }
    catch {
        if ((Get-Date) -gt $until) { throw "A Unity is still open on the copy ($lock is locked) after $WaitMinutes minutes." }
        Write-Host "The copy is in use by another check ($lock is locked): waiting..."
        Start-Sleep -Seconds 30
    }
}
# ... and its Unity gone altogether: one still closing (its lock already let go) made the next quit at once, with no report.
while (@(Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" | Where-Object { $_.CommandLine -and $_.CommandLine.Contains($Copy) }).Count -gt 0) {
    if ((Get-Date) -gt $until) { throw "A Unity still runs on the copy after $WaitMinutes minutes." }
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
    robocopy $root $Copy /MIR /XD @($skipDirs + 'Library') /XF @skipFiles /R:1 /W:1 /MT:16 /NP /NFL /NDL | Out-Null
}
if ($LASTEXITCODE -ge 8) { throw "robocopy failed ($LASTEXITCODE)" }
# Left out: robocopy does not purge what it excludes, so take an older copy of them out of the copy's Assets.
foreach ($pattern in $Leave) {
    Get-ChildItem -LiteralPath (Join-Path $Copy 'Assets') -Recurse -File -Filter $pattern -ErrorAction SilentlyContinue |
        ForEach-Object { Write-Host "Left out of the copy: $($_.FullName)"; Remove-Item -LiteralPath $_.FullName }
}
if ($Committed) {
    # (the next run's mirror brings the copy back to the project's own files)
    foreach ($line in @(git -C $root -c core.quotepath=off status --porcelain=v1 --untracked-files=all -- Assets)) {
        $path = $line.Substring(3).Trim('"')
        if ($path -like '*PawnRushGlareCheck.cs*') { continue }
        $there = Join-Path $Copy $path
        if ($line.StartsWith('??')) { Remove-Item -LiteralPath $there -ErrorAction SilentlyContinue; continue }
        cmd /c "git -C `"$root`" cat-file --filters `"HEAD:$path`" > `"$there`""
        if ($LASTEXITCODE -ne 0) { throw "git could not give the committed $path" }
        Write-Host "As committed: $path"
    }
}
# PITFALLS #53: a Library copied from the real project keeps that editor's process files.
foreach ($f in 'ilpp.pid', 'EditorInstance.json', 'ArtifactDB-lock', 'SourceAssetDB-lock') {
    Remove-Item -LiteralPath (Join-Path $Copy "Library/$f") -ErrorAction SilentlyContinue
}
$logs = Join-Path $Copy 'Logs'
New-Item -ItemType Directory -Path $logs -Force | Out-Null
$unityLog = Join-Path $logs 'pawnrushglare_unity.log'
$arguments = @('-batchmode', '-projectPath', "`"$Copy`"", '-executeMethod', 'ChessFight.PawnRush.Editor.PawnRushGlareCheck.RunBatch', '-logFile', "`"$unityLog`"")
if ($Map) { $arguments += @('-glareMap', $Map) }
if ($Poses) { $arguments += @('-glarePoses', "`"$((Resolve-Path -LiteralPath $Poses).Path)`"") }
if ($Near) { $arguments += @('-glareNear', $Near) }
if ($Blades) { $arguments += @('-glareBlades', $Blades) }
if ($KeepProbes) { $arguments += @('-glareKeepProbes', '1') }
if ($Real) { $arguments += @('-glareReal', '1') }
if ($Size) { $arguments += @('-glareSize', $Size) }
if ($Walk) { $arguments += @('-glareWalk', '1') }
if ($NoSweep) { $arguments += @('-glareSweep', '0') }
$started = Get-Date
# (not -Wait: that waits for every program Unity started as well)
$unity = Start-Process -FilePath (Join-Path $UnityEditor 'Unity.exe') -ArgumentList $arguments -PassThru
$null = $unity.Handle      # kept, or ExitCode reads empty
$unity.WaitForExit()
$results = Join-Path $logs 'PawnRushGlare'
$report = Join-Path $results 'glare.txt'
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
