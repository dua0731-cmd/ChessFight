param(
    [string]$Copy = 'C:\유니티\ChessFight_TestCopy',
    [string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor',
    [switch]$Play,
    [switch]$Shots,
    [switch]$Grey,
    [switch]$NoLod,
    [switch]$ZFight,
    [switch]$ZFix,
    [switch]$Fps,
    [string]$Pick = '',
    [int]$WaitMinutes = 90
)
# R1123: the royal jewel workshop's (왕실 세공실) grey-box checks on the shared copy of this project, so the Editor can keep
# the original open (Run-KingsCabinet.ps1's way). Waits while another session's Unity holds the copy's lock (the new-map
# sessions and main's share it; never closes it), brings the copy up to date with this folder (never the copy's own
# Library), then runs RoyalJewelWorkshopValidation.RunBatch there in batch mode with a graphics device: Edit mode only - the
# section checks, what is there, the floors, which faces can be held and where the two ladders top out, the clocks, where
# the lights end and that nothing is in their way, the prisms' draw and frames, the grindstones' tops, the path measured
# through the game camera (the 12-18 method) and pictures with every device where the shared clock has it. With -Play it
# runs RoyalJewelWorkshopPlayCheck.RunPlayBatch instead: the section in Play for 15 s with stand-ins the devices should or
# should not reach. Results: <copy>/Logs/RoyalJewelWorkshopValidation (jewel.txt, play.txt, *.png), Unity's log
# <copy>/Logs/royaljewelworkshop_unity.log. Not a play test with people and not online.
#   ./Tools/Run-RoyalJewelWorkshop.ps1
#   ./Tools/Run-RoyalJewelWorkshop.ps1 -Play
# 12-22 (the models in Unity): with -Shots it runs RoyalJewelWorkshopPlayShots.RunBatch instead: pictures in Play with the
# Blender models (RoyalJewelWorkshopDressing) from jw_map.py's own places. -Grey: the dressing off; -NoLod: no far halves;
# -Pick <names' starts, comma apart>; -Fps: after them the camera flies the way and the frame times are written; -ZFight:
# scans the faces lying in one plane over each other as drawn (zfight.txt) and draws each view again with other depths to
# count the pixels that really flicker (shots.txt, flicker_*.png); -ZFix: the same with the pushes off, and writes
# the pushes, copied here to Assets/Resources/RoyalJewelWorkshop/zfix.txt - run it again after jw_export.py.
# Results: <copy>/Logs/RoyalJewelWorkshopShots (shots.txt, *.png).
#   ./Tools/Run-RoyalJewelWorkshop.ps1 -Shots [-Grey] [-NoLod] [-Fps] [-Pick jw_start]
#   ./Tools/Run-RoyalJewelWorkshop.ps1 -Shots -ZFix -Pick zf_none
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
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
$unityLog = Join-Path $logs 'royaljewelworkshop_unity.log'
$method = if ($Shots) { 'ChessFight.PawnRush.Editor.RoyalJewelWorkshopPlayShots.RunBatch' } elseif ($Play) { 'ChessFight.PawnRush.Editor.RoyalJewelWorkshopPlayCheck.RunPlayBatch' } else { 'ChessFight.PawnRush.Editor.RoyalJewelWorkshopValidation.RunBatch' }
$arguments = @('-batchmode', '-projectPath', "`"$Copy`"", '-executeMethod', $method, '-logFile', "`"$unityLog`"")
if ($Shots -and $Pick) { $arguments += @('-jwShots', $Pick) }
if ($Shots -and $Grey) { $arguments += '-jwGrey' }
if ($Shots -and $NoLod) { $arguments += '-jwNoLod' }
if ($Shots -and $Fps) { $arguments += '-jwFps' }
if ($Shots -and $ZFight) { $arguments += '-jwZFight' }
if ($Shots -and $ZFix) { $arguments += '-jwZFix' }
Write-Host "Running $method in Unity (batch mode)..."
$started = Get-Date
$unity = Start-Process -FilePath (Join-Path $UnityEditor 'Unity.exe') -ArgumentList $arguments -Wait -PassThru
$report = if ($Shots) { Join-Path $logs 'RoyalJewelWorkshopShots/shots.txt' } else { Join-Path $logs ('RoyalJewelWorkshopValidation/' + $(if ($Play) { 'play.txt' } else { 'jewel.txt' })) }
if ((Test-Path -LiteralPath $report) -and (Get-Item -LiteralPath $report).LastWriteTime -ge $started) {
    Get-Content -LiteralPath $report -Encoding UTF8
} else {
    Write-Host "No report from this run at $report; the end of Unity's log:"
    if (Test-Path -LiteralPath $unityLog) { Get-Content -LiteralPath $unityLog -Tail 40 -Encoding UTF8 }
}
$zfixMade = Join-Path $logs 'RoyalJewelWorkshopShots/zfix.txt'
if ($Shots -and $ZFix -and (Test-Path -LiteralPath $zfixMade) -and (Get-Item -LiteralPath $zfixMade).LastWriteTime -ge $started) {
    Copy-Item -LiteralPath $zfixMade -Destination (Join-Path $root 'Assets/Resources/RoyalJewelWorkshop/zfix.txt') -Force
    Write-Host 'zfix.txt copied to Assets/Resources/RoyalJewelWorkshop/zfix.txt'
}
Write-Host "Unity exit code $($unity.ExitCode); results in $(Join-Path $logs 'RoyalJewelWorkshopValidation'), Unity's log $unityLog"
exit $unity.ExitCode
