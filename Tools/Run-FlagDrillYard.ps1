param(
    [string]$Copy = 'C:\유니티\ChessFight_TestCopy',
    [string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor',
    [switch]$Play,
    [switch]$Dressed,
    [switch]$Shots,
    [switch]$ZFight,
    [switch]$ZFix,
    [switch]$NoFix,
    [string]$Pick = ''
)
# R1080 12-16: with -Shots it runs FlagDrillYardPlayShots.RunBatch instead: pictures in Play (the models, the grey boxes
# still drawing), -Pick by the start of their names (fdy_02,zf_; none: all; zf_none: no pictures). Results
# <copy>/Logs/FlagDrillYardShots (*.png, shots.txt). With -ZFight / -ZFix it scans the yard for z-fighting after them
# (FlagDrillYardZFight: two drawn faces in one plane over each other): -ZFight as drawn (zfight.txt), -ZFix without
# FlagDrillYardDressing.ZFix's pushes, writing the pushes and copying them here to Assets/Resources/FlagDrillYard/zfix.txt
# (again after a drill-yard model is exported). -NoFix: the pictures without the pushes (the "before").
#   ./Tools/Run-FlagDrillYard.ps1 -Shots -ZFix -Pick zf_none
#   ./Tools/Run-FlagDrillYard.ps1 -Shots -ZFight -Pick zf_none
#   ./Tools/Run-FlagDrillYard.ps1 -Shots -Pick zf_ [-NoFix]
# R1070: the flag drill yard's (깃발 연무뜰) grey-box checks on a copy of this project, so the Editor can keep the original
# open (Tools/Run-KnightStables.ps1's way). Brings the copy up to date with this folder (never the copy's own Library), then
# runs FlagDrillYardValidation.RunBatch there in batch mode with a graphics device: Edit mode only - the section checks, what
# is there, which faces can be held, where each climb's top-out lands, floors that come and go or tilt, the colour guards'
# gaps, the clock's functions at their marked times, and 12 pictures with every device where the shared clock has it. With
# -Play it runs FlagDrillYardPlayCheck.RunPlayBatch instead: the section in Play for 16.4 s with stand-ins the devices
# should or should not reach. Results: <copy>/Logs/FlagDrillYardValidation (drillyard.txt, play.txt, *.png), Unity's log
# <copy>/Logs/flagdrillyard_unity.log. Not a play test with people and not online.
#   ./Tools/Run-FlagDrillYard.ps1
#   ./Tools/Run-FlagDrillYard.ps1 -Play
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
$unityLog = Join-Path $logs 'flagdrillyard_unity.log'
if ($Shots) {
    $method = 'ChessFight.PawnRush.Editor.FlagDrillYardPlayShots.RunBatch'
    $arguments = @('-batchmode', '-projectPath', "`"$Copy`"", '-executeMethod', $method, '-logFile', "`"$unityLog`"")
    if ($Pick) { $arguments += @('-fdyShots', "`"$Pick`"") }
    if ($ZFight) { $arguments += '-fdyZFight' }
    if ($ZFix) { $arguments += '-fdyZFix' }
    if ($NoFix) { $arguments += '-fdyNoFix' }
    Write-Host "Running $method in Unity (batch mode, Play)..."
    $started = Get-Date
    $unity = Start-Process -FilePath (Join-Path $UnityEditor 'Unity.exe') -ArgumentList $arguments -Wait -PassThru
    $report = Join-Path $logs 'FlagDrillYardShots/shots.txt'
    if ((Test-Path -LiteralPath $report) -and (Get-Item -LiteralPath $report).LastWriteTime -ge $started) {
        Get-Content -LiteralPath $report -Encoding UTF8
    } else {
        Write-Host "No report from this run at $report; the end of Unity's log:"
        if (Test-Path -LiteralPath $unityLog) { Get-Content -LiteralPath $unityLog -Tail 40 -Encoding UTF8 }
    }
    $zfixMade = Join-Path $logs 'FlagDrillYardShots/zfix.txt'
    if ($ZFix -and (Test-Path -LiteralPath $zfixMade) -and (Get-Item -LiteralPath $zfixMade).LastWriteTime -ge $started) {
        Copy-Item -LiteralPath $zfixMade -Destination (Join-Path $root 'Assets/Resources/FlagDrillYard/zfix.txt') -Force
        Write-Host "zfix.txt copied to Assets/Resources/FlagDrillYard/zfix.txt"
    }
    Write-Host "Unity exit code $($unity.ExitCode); pictures in $(Join-Path $logs 'FlagDrillYardShots')"
    exit $unity.ExitCode
}
# -Dressed (12-12): the Edit checks with the models laid over the grey box (FlagDrillYardDressing), pictures dressed_*.png.
$method = if ($Play) { 'ChessFight.PawnRush.Editor.FlagDrillYardPlayCheck.RunPlayBatch' } elseif ($Dressed) { 'ChessFight.PawnRush.Editor.FlagDrillYardValidation.RunDressedBatch' } else { 'ChessFight.PawnRush.Editor.FlagDrillYardValidation.RunBatch' }
$arguments = @('-batchmode', '-projectPath', "`"$Copy`"", '-executeMethod', $method, '-logFile', "`"$unityLog`"")
Write-Host "Running $method in Unity (batch mode)..."
$started = Get-Date
$unity = Start-Process -FilePath (Join-Path $UnityEditor 'Unity.exe') -ArgumentList $arguments -Wait -PassThru
$report = Join-Path $logs ('FlagDrillYardValidation/' + $(if ($Play) { 'play.txt' } else { 'drillyard.txt' }))
if ((Test-Path -LiteralPath $report) -and (Get-Item -LiteralPath $report).LastWriteTime -ge $started) {
    Get-Content -LiteralPath $report -Encoding UTF8
} else {
    Write-Host "No report from this run at $report; the end of Unity's log:"
    if (Test-Path -LiteralPath $unityLog) { Get-Content -LiteralPath $unityLog -Tail 40 -Encoding UTF8 }
}
Write-Host "Unity exit code $($unity.ExitCode); results in $(Join-Path $logs 'FlagDrillYardValidation'), Unity's log $unityLog"
exit $unity.ExitCode
