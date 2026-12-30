param(
    [string]$Copy = 'C:\유니티\ChessFight_TestCopy',
    [string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor',
    [switch]$Play,
    [switch]$Way,
    [switch]$Shots,
    [string]$Over = '',
    [string]$Out = '',
    [int]$WaitMinutes = 90
)
# R1122: the Royal Alchemy Lab's (왕실 연금술실) grey-box checks on the shared copy of this project, so the Editor can keep
# the original open (Run-KingsCabinet.ps1's way). Waits while another session's Unity holds the copy's lock (the four new-map
# sessions and main's share it; never closes it), brings the copy up to date with this folder (never the copy's own
# Library), then runs RoyalAlchemyLabValidation.RunBatch there in batch mode with a graphics device: Edit mode only - the
# section checks, what is there, which faces can be held, the worm's top-out, the floors and where the pipe circles put the
# pawns, the clock's functions, the forked pipes' draw, the way on screen measured with the game's camera (view.csv), and
# pictures with every device where the shared clock has it. With -Play it runs RoyalAlchemyLabPlayCheck.RunPlayBatch
# instead: the section in Play for 16 s with stand-ins the devices should or should not reach, then the real pawn on every
# super jump. 12-28: -Over <folder>: files not in the project yet (its layout, Assets/...), laid over the copy only, to check a
# change while somebody plays in the Editor. -Out <folder>: the report and the pictures copied there. -Way: bakes the lab's floor
# arrows instead (WayLineBake, Assets/Resources/WayDecals; with -Out the file goes there). One run at a time on the copy (a
# mutex every Run-*.ps1 with -Over shares). -Shots (12-29): the Blender models hung in Play, checked and pictured beside the grey
# box (RoyalAlchemyLabPlayShots, Logs/RoyalAlchemyLabShots). Results:
# <copy>/Logs/RoyalAlchemyLabValidation (lab.txt, play.txt, view.csv, *.png), Unity's log <copy>/Logs/alchemylab_unity.log.
# Not a play test with people and not online.
#   ./Tools/Run-RoyalAlchemyLab.ps1
#   ./Tools/Run-RoyalAlchemyLab.ps1 -Play
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
# (12-28: run from a folder that held only the changed files, it took that for the project and emptied the copy down to them)
if (!(Test-Path -LiteralPath (Join-Path $root 'ProjectSettings/ProjectVersion.txt'))) { throw "$root is not the project: run the script in the project's own Tools folder (-Over lays other files over the copy)." }
$turn = New-Object System.Threading.Mutex($false, ('ChessFightCheck_' + ($Copy.ToLowerInvariant() -replace '[^0-9a-z]', '_')))
try { $mine = $turn.WaitOne([TimeSpan]::FromMinutes($WaitMinutes)) } catch [System.Threading.AbandonedMutexException] { $mine = $true }
if (!$mine) { throw "Another check still has its turn on $Copy after $WaitMinutes minutes." }
$lock = Join-Path $Copy 'Temp/UnityLockfile'
function Test-CopyLocked {
    if (!(Test-Path -LiteralPath $lock)) { return $false }
    try { [System.IO.File]::Open($lock, 'Open', 'ReadWrite', 'None').Dispose(); return $false }
    catch { return $true }
}
$until = (Get-Date).AddMinutes($WaitMinutes)
while (Test-CopyLocked) {
    if ((Get-Date) -gt $until) { throw "The copy is still locked after $WaitMinutes minutes ($lock): another Unity is on it." }
    Write-Host "Another Unity holds the copy ($lock); waiting..."
    Start-Sleep -Seconds 30
}
# ... and its Unity gone altogether: one still closing (its lock already let go) made the next quit at once, with no report.
while (@(Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" | Where-Object { $_.CommandLine -and $_.CommandLine.Contains($Copy) }).Count -gt 0) {
    if ((Get-Date) -gt $until) { throw "A Unity still runs on the copy after $WaitMinutes minutes." }
    Start-Sleep -Seconds 3
}
$skipDirs = @('.git', 'Temp', 'Logs', 'obj', '.vs', '.vscode')
# The player builds and play logs are not part of the check: neither copied nor purged there.
$skipDirs += @((Join-Path $root 'Builds'), (Join-Path $Copy 'Builds'))
$skipFiles = @('*.csproj', '*.sln', '*.slnx')
if (!(Test-Path -LiteralPath (Join-Path $Copy 'Library'))) {
    Write-Host "Making the copy (first time, with the Library): $Copy"
    robocopy $root $Copy /MIR /XD @skipDirs /XF @skipFiles /R:1 /W:1 /MT:16 /NP /NFL /NDL | Out-Null
} else {
    Write-Host "Bringing the copy up to date: $Copy"
    robocopy $root $Copy /MIR /XD @($skipDirs + 'Library') /XF @skipFiles /R:1 /W:1 /MT:16 /NP /NFL /NDL | Out-Null
}
if ($LASTEXITCODE -ge 8) { throw "robocopy failed ($LASTEXITCODE)" }
if ($Over) {
    robocopy $Over $Copy /E /IS /IT /R:1 /W:1 /NP /NFL /NDL | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "robocopy of -Over failed ($LASTEXITCODE)" }
}
# PITFALLS #53: a Library copied from the real project keeps that editor's process files.
foreach ($f in 'ilpp.pid', 'EditorInstance.json', 'ArtifactDB-lock', 'SourceAssetDB-lock') {
    Remove-Item -LiteralPath (Join-Path $Copy "Library/$f") -ErrorAction SilentlyContinue
}
$logs = Join-Path $Copy 'Logs'
New-Item -ItemType Directory -Path $logs -Force | Out-Null
$unityLog = Join-Path $logs 'alchemylab_unity.log'
$method = if ($Play) { 'ChessFight.PawnRush.Editor.RoyalAlchemyLabPlayCheck.RunPlayBatch' } else { 'ChessFight.PawnRush.Editor.RoyalAlchemyLabValidation.RunBatch' }
$arguments = @('-batchmode', '-projectPath', "`"$Copy`"", '-executeMethod', $method, '-logFile', "`"$unityLog`"")
if ($Way) {
    $method = 'ChessFight.PawnRush.Editor.WayLineBake.RunBatch'
    $arguments = @('-batchmode', '-projectPath', "`"$Copy`"", '-executeMethod', $method, '-logFile', "`"$unityLog`"", '-wdMaps', 'RoyalAlchemyLab')
}
if ($Shots) {
    $method = 'ChessFight.PawnRush.Editor.RoyalAlchemyLabPlayShots.RunBatch'
    $arguments = @('-batchmode', '-projectPath', "`"$Copy`"", '-executeMethod', $method, '-logFile', "`"$unityLog`"")
}
Write-Host "Running $method in Unity (batch mode)..."
$started = Get-Date
# (not -Wait: that waits for every program Unity started as well)
$unity = Start-Process -FilePath (Join-Path $UnityEditor 'Unity.exe') -ArgumentList $arguments -PassThru
$null = $unity.Handle      # kept, or ExitCode reads empty
$unity.WaitForExit()
$results = Join-Path $logs $(if ($Way) { 'WayDecals/lines' } elseif ($Shots) { 'RoyalAlchemyLabShots' } else { 'RoyalAlchemyLabValidation' })
$report = Join-Path $results $(if ($Way) { 'bake.txt' } elseif ($Shots) { 'shots.txt' } elseif ($Play) { 'play.txt' } else { 'lab.txt' })
if ((Test-Path -LiteralPath $report) -and (Get-Item -LiteralPath $report).LastWriteTime -ge $started) {
    Get-Content -LiteralPath $report -Encoding UTF8
} else {
    Write-Host "No report from this run at $report; the compile errors and the end of Unity's log:"
    if (Test-Path -LiteralPath $unityLog) {
        Get-Content -LiteralPath $unityLog -Encoding UTF8 | Select-String 'error CS' | Select-Object -First 30 -Unique
        Get-Content -LiteralPath $unityLog -Tail 30 -Encoding UTF8
    }
}
if ($Out) {
    New-Item -ItemType Directory -Path $Out -Force | Out-Null
    Get-ChildItem -LiteralPath $results -File -ErrorAction SilentlyContinue | Where-Object { $_.LastWriteTime -ge $started } | Copy-Item -Destination $Out -Force
    Copy-Item -LiteralPath $unityLog -Destination $Out -Force -ErrorAction SilentlyContinue
}
$turn.ReleaseMutex()
Write-Host ("Unity exit code $($unity.ExitCode), " + [int]((Get-Date) - $started).TotalSeconds + " s; results in $results, Unity's log $unityLog")
exit $unity.ExitCode
