param(
    [string]$Copy = 'C:\유니티\ChessFight_TestCopy',
    [string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor',
    [switch]$Play
)
# R1082: the royal clock tower's (왕실 시계탑, design v0.2) grey-box checks on a copy of this project, so the Editor can keep the original open
# (the rooks' rampart walk's way). Brings the copy up to date with this folder (never the copy's own Library), then runs
# RoyalClockTowerValidation.RunBatch there in batch mode with a graphics device: Edit mode only - the section checks, what is
# there, which faces can be held, the climbs' top-outs (ladders, louvres, beams), the floors under the way, the clock's functions at their marked
# times, and 25 pictures with every device where the shared clock has it. With -Play it runs
# RoyalClockTowerPlayCheck.RunPlayBatch instead: the section in Play for 14 s with stand-ins the devices should or should not
# reach. Results: <copy>/Logs/RoyalClockTowerValidation (tower.txt, play.txt, *.png), Unity's log
# <copy>/Logs/royalclocktower_unity.log. Not a play test with people and not online. Another session's check on the same copy
# holds its lock: this one then stops before touching the copy.
#   ./Tools/Run-RoyalClockTower.ps1
#   ./Tools/Run-RoyalClockTower.ps1 -Play
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$lock = Join-Path $Copy 'Temp/UnityLockfile'
if (Test-Path -LiteralPath $lock) {
    try { [System.IO.File]::Open($lock, 'Open', 'ReadWrite', 'None').Dispose() }
    catch { throw "A Unity is still open on the copy ($lock is locked): close it or end the leftover Unity.exe, then run again." }
}
$skipDirs = @('.git', 'Temp', 'Logs', 'obj', '.vs', '.vscode')
$skipFiles = @('*.csproj', '*.sln', '*.slnx')
if (!(Test-Path -LiteralPath (Join-Path $Copy 'Library'))) {
    Write-Host "Making the copy (first time, with the Library): $Copy"
    robocopy $root $Copy /MIR /XD @skipDirs /XF @skipFiles /R:1 /W:1 /MT:16 /NP /NFL /NDL | Out-Null
} else {
    Write-Host "Bringing the copy up to date: $Copy"
    robocopy $root $Copy /MIR /XD @($skipDirs + 'Library') /XF @skipFiles /R:1 /W:1 /MT:16 /NP /NFL /NDL | Out-Null
}
if ($LASTEXITCODE -ge 8) { throw "robocopy failed ($LASTEXITCODE)" }
# PITFALLS #53: a Library copied from the real project keeps that editor's process files.
foreach ($f in 'ilpp.pid', 'EditorInstance.json', 'ArtifactDB-lock', 'SourceAssetDB-lock') {
    Remove-Item -LiteralPath (Join-Path $Copy "Library/$f") -ErrorAction SilentlyContinue
}
$logs = Join-Path $Copy 'Logs'
New-Item -ItemType Directory -Path $logs -Force | Out-Null
$unityLog = Join-Path $logs 'royalclocktower_unity.log'
$method = if ($Play) { 'ChessFight.PawnRush.Editor.RoyalClockTowerPlayCheck.RunPlayBatch' } else { 'ChessFight.PawnRush.Editor.RoyalClockTowerValidation.RunBatch' }
$arguments = @('-batchmode', '-projectPath', "`"$Copy`"", '-executeMethod', $method, '-logFile', "`"$unityLog`"")
Write-Host "Running $method in Unity (batch mode)..."
$started = Get-Date
$unity = Start-Process -FilePath (Join-Path $UnityEditor 'Unity.exe') -ArgumentList $arguments -Wait -PassThru
$report = Join-Path $logs ('RoyalClockTowerValidation/' + $(if ($Play) { 'play.txt' } else { 'tower.txt' }))
if ((Test-Path -LiteralPath $report) -and (Get-Item -LiteralPath $report).LastWriteTime -ge $started) {
    Get-Content -LiteralPath $report -Encoding UTF8
} else {
    Write-Host "No report from this run at $report; the end of Unity's log:"
    if (Test-Path -LiteralPath $unityLog) { Get-Content -LiteralPath $unityLog -Tail 40 -Encoding UTF8 }
}
Write-Host "Unity exit code $($unity.ExitCode); results in $(Join-Path $logs 'RoyalClockTowerValidation'), Unity's log $unityLog"
exit $unity.ExitCode
