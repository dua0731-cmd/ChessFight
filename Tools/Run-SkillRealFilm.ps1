param(
    [string]$Copy = 'C:\유니티\ChessFight_TestCopy',
    [string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor',
    [string]$Shots = 'RingShove,StepsDiag,DiagHit,RopePassant,JumpStomp,BackKick4,Neigh,PinBeam,HolyWater4,Sermon,CrossRope,Strongman,WallBuild,Timber,GatePig,Insolent,Procession,QueenSac4',
    [string]$Note = '',
    [string]$Team = '',
    [string]$View = '',
    [string]$Look = 'real',
    [string]$Floor = '',
    [string[]]$Leave = @(),
    [string]$Over = '',
    [int]$WaitMinutes = 90,
    [int]$Limit = 1800,
    [int]$Workers = 0,
    [switch]$NoPicture,
    [string]$Out = ''
)
# R1227: films Pawn Rush's skills (PawnRushFxSheet's shots) on a copy of this project, so the Editor can keep the original
# open: every frame of each shot and one contact sheet a shot. -Look real draws the new real looks (the skill test scene's),
# -Look comic the old ones, to compare. -Floor dark lays dark boards over the scene's near white floor. -Team white|black, -View self|enemy|spectator as Film-SkillFx.ps1. -Out <folder>:
# the sheets (and, with -Frames inside it, nothing else) copied there.
#   ./Tools/Run-SkillRealFilm.ps1 [-Shots StepsDiag,DiagHit] [-Look comic] [-Out <folder>] [-Over <folder>]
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
# -Over <folder>: files not in the project yet (its layout, Assets/...), laid over the copy only: to check a change while
# somebody plays in the Editor, when no script may change in the project itself.
if ($Over) {
    robocopy $Over $Copy /E /IS /IT /R:1 /W:1 /NP /NFL /NDL | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "robocopy of -Over failed ($LASTEXITCODE)" }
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
$film = Join-Path $logs 'SkillRealFilm'
New-Item -ItemType Directory -Path $film -Force | Out-Null
$unityLog = Join-Path $logs 'skillrealfilm_unity.log'
$arguments = @('-batchmode', '-projectPath', "`"$Copy`"", '-executeMethod', 'ChessFight.RagdollLab.Editor.PawnRushFxSheetBatch.Run',
               '-fxShots', $Shots, '-fxOut', "`"$film`"", '-fxLimit', "$Limit", '-fxLook', $Look, '-fxFloor', $(if ($Floor) { $Floor } else { 'light' }), '-logFile', "`"$unityLog`"")
if ($Note) { $arguments += @('-fxNote', "`"$Note`"") }
if ($NoPicture) { $arguments += '-nographics' }   # (numbers, moments and sounds only: about half the memory)
if ($Workers -gt 0) { $arguments += @('-job-worker-count', "$Workers") }   # (fewer threads, less memory)
if ($Team) { $arguments += @('-fxTeam', $Team) }
if ($View) { $arguments += @('-fxView', $View) }
$started = Get-Date
$unity = Start-Process -FilePath (Join-Path $UnityEditor 'Unity.exe') -ArgumentList $arguments -PassThru
$null = $unity.Handle      # kept, or ExitCode reads empty
$unity.WaitForExit()
if (Test-Path -LiteralPath $unityLog) {
    Get-Content -LiteralPath $unityLog -Encoding UTF8 | Select-String '\[FxSheet\]|error CS|Exception|Shader error' | Select-Object -Last 60 | ForEach-Object { $_.Line }
}
if ($Out) {
    New-Item -ItemType Directory -Path $Out -Force | Out-Null
    Get-ChildItem -LiteralPath $film | Where-Object { $_.LastWriteTime -ge $started } | Copy-Item -Destination $Out -Recurse -Force
    Copy-Item -LiteralPath $unityLog -Destination $Out -Force -ErrorAction SilentlyContinue
}
$turn.ReleaseMutex()
Write-Host ("Unity exit code $($unity.ExitCode), " + [int]((Get-Date) - $started).TotalSeconds + " s")
exit $unity.ExitCode
