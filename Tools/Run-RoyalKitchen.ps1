param(
    [string]$Copy = 'C:\유니티\ChessFight_TestCopy',
    [string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor',
    [switch]$Play,
    [switch]$Shots,
    [string]$Pick = '',
    [switch]$Grey,
    [switch]$NoLod,
    [switch]$ZFight,
    [switch]$ZFix
)
# R1069: the royal kitchen's (왕궁 주방) grey-box checks on a copy of this project, so the Editor can keep the original open
# (the rooks' rampart walk's way). Brings the copy up to date with this folder (never the copy's own Library), then runs
# RoyalKitchenValidation.RunBatch there in batch mode with a graphics device: Edit mode only - the section checks, what is
# there, which faces can be held, the riser pipe's top-out, floors that come and go, the clock's functions at their marked
# times (and the pulls on a rider), and 14 pictures with every device where the shared clock has it. With -Play it runs
# RoyalKitchenPlayCheck.RunPlayBatch instead: the section in Play for 12 s with stand-ins the devices should or should not
# reach. Results: <copy>/Logs/RoyalKitchenValidation (kitchen.txt, play.txt, *.png), Unity's log
# <copy>/Logs/royalkitchen_unity.log. Not a play test with people and not online. Another session's check on the same copy
# holds its lock: this one then stops before touching the copy.
#   ./Tools/Run-RoyalKitchen.ps1
#   ./Tools/Run-RoyalKitchen.ps1 -Play
# R1097: with -Shots it runs RoyalKitchenPlayShots.RunBatch instead: pictures in Play, so the dressing (the Blender models,
# RoyalKitchenDressing) is in them; -Pick k1,rk_04 picks by zone or name start; -Grey the same places with the dressing
# off (names end in _grey); -NoLod every model whole. Results <copy>/Logs/RoyalKitchenShots (*.png, shots.txt).
#   ./Tools/Run-RoyalKitchen.ps1 -Shots -Pick k1
#   ./Tools/Run-RoyalKitchen.ps1 -Shots -Pick k1 -Grey
# 12-16 (z-fighting): -ZFight scans for faces in one plane over each other as drawn (RoyalKitchenZFight, zfight.txt /
# .csv in RoyalKitchenShots); -ZFix the same without RoyalKitchenDressing.ZFix's pushes, and writes the pushes and copies
# them here to Assets/Resources/RoyalKitchen/zfix.txt - again after a kitchen model is exported. -Pick zf_none: no pictures.
#   ./Tools/Run-RoyalKitchen.ps1 -Shots -ZFight -Pick zf_none
#   ./Tools/Run-RoyalKitchen.ps1 -Shots -ZFix -Pick zf_none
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
$unityLog = Join-Path $logs 'royalkitchen_unity.log'
if ($Shots) {
    $method = 'ChessFight.PawnRush.Editor.RoyalKitchenPlayShots.RunBatch'
    $arguments = @('-batchmode', '-projectPath', "`"$Copy`"", '-executeMethod', $method, '-logFile', "`"$unityLog`"")
    if ($Pick) { $arguments += @('-rkShots', "`"$Pick`"") }
    if ($Grey) { $arguments += '-rkGrey' }
    if ($NoLod) { $arguments += '-rkNoLod' }
    if ($ZFight) { $arguments += '-rkZFight' }
    if ($ZFix) { $arguments += '-rkZFix' }
    Write-Host "Running $method in Unity (batch mode, Play)..."
    $started = Get-Date
    $unity = Start-Process -FilePath (Join-Path $UnityEditor 'Unity.exe') -ArgumentList $arguments -Wait -PassThru
    $report = Join-Path $logs 'RoyalKitchenShots/shots.txt'
    if ((Test-Path -LiteralPath $report) -and (Get-Item -LiteralPath $report).LastWriteTime -ge $started) {
        Get-Content -LiteralPath $report -Encoding UTF8 -Tail 40
    } else {
        Write-Host "No report from this run at $report; the end of Unity's log:"
        if (Test-Path -LiteralPath $unityLog) { Get-Content -LiteralPath $unityLog -Tail 40 -Encoding UTF8 }
    }
    $zfixMade = Join-Path $logs 'RoyalKitchenShots/zfix.txt'
    if ($ZFix -and (Test-Path -LiteralPath $zfixMade) -and (Get-Item -LiteralPath $zfixMade).LastWriteTime -ge $started) {
        Copy-Item -LiteralPath $zfixMade -Destination (Join-Path $root 'Assets/Resources/RoyalKitchen/zfix.txt') -Force
        Write-Host "zfix.txt copied to Assets/Resources/RoyalKitchen/zfix.txt"
    }
    Write-Host "Unity exit code $($unity.ExitCode); pictures in $(Join-Path $logs 'RoyalKitchenShots')"
    exit $unity.ExitCode
}
$method = if ($Play) { 'ChessFight.PawnRush.Editor.RoyalKitchenPlayCheck.RunPlayBatch' } else { 'ChessFight.PawnRush.Editor.RoyalKitchenValidation.RunBatch' }
$arguments = @('-batchmode', '-projectPath', "`"$Copy`"", '-executeMethod', $method, '-logFile', "`"$unityLog`"")
Write-Host "Running $method in Unity (batch mode)..."
$started = Get-Date
$unity = Start-Process -FilePath (Join-Path $UnityEditor 'Unity.exe') -ArgumentList $arguments -Wait -PassThru
$report = Join-Path $logs ('RoyalKitchenValidation/' + $(if ($Play) { 'play.txt' } else { 'kitchen.txt' }))
if ((Test-Path -LiteralPath $report) -and (Get-Item -LiteralPath $report).LastWriteTime -ge $started) {
    Get-Content -LiteralPath $report -Encoding UTF8
} else {
    Write-Host "No report from this run at $report; the end of Unity's log:"
    if (Test-Path -LiteralPath $unityLog) { Get-Content -LiteralPath $unityLog -Tail 40 -Encoding UTF8 }
}
Write-Host "Unity exit code $($unity.ExitCode); results in $(Join-Path $logs 'RoyalKitchenValidation'), Unity's log $unityLog"
exit $unity.ExitCode
