param(
    [string]$Copy = 'C:\유니티\ChessFight_TestCopy',
    [string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor',
    [switch]$Play,
    [switch]$Shots,
    [switch]$Grey,
    [switch]$NoLod,
    [switch]$ZFight,
    [switch]$ZFix,
    [string]$Pick = '',
    [int]$WaitMinutes = 90
)
# R1120: the royal ice pond's (왕실 얼음 연못) grey-box checks on a copy of this project, so the Editor can keep the original
# open (Run-KingsCabinet.ps1's way). Brings the copy up to date with this folder (never the copy's own Library), then runs
# RoyalIcePondValidation.RunBatch there in batch mode with a graphics device: Edit mode only - the section checks, what
# is there, floors, which faces can be held, the top-outs (the pavilion's eave, the tower's lattice), the clock over a
# cycle, the ice house's draw, what the game's camera sees of the way (R1119's 70 % and 15 % rules, way.txt) and
# pictures with every device where the shared clock has it. With -Play it runs RoyalIcePondPlayCheck.RunPlayBatch
# instead: the section in Play for 15 s with stand-ins the devices should or should not reach. Results:
# <copy>/Logs/RoyalIcePondValidation (pond.txt, way.txt, play.txt, *.png), Unity's log <copy>/Logs/royalicepond_unity.log.
# Not a play test with people and not online. Other sessions use the same copy: while a Unity holds its lock this one
# waits (up to -WaitMinutes) before touching it.
#   ./Tools/Run-RoyalIcePond.ps1
#   ./Tools/Run-RoyalIcePond.ps1 -Play
# R1120 step 5 (12-21): with -Shots it runs RoyalIcePondPlayShots.RunBatch instead: pictures in Play with the Blender
# models (RoyalIcePondDressing; -Grey: the same places with the dressing off, -Pick entry or a name's start). Results:
# <copy>/Logs/RoyalIcePondShots (shots.txt, *.png).
#   ./Tools/Run-RoyalIcePond.ps1 -Shots [-Grey] [-Pick entry]
# R1120 step 7 (12-21): -Shots -NoLod draws every model whole (no far halves, names end in _nolod) for comparing.
# R1120 step 8 (12-21, z-fighting): -Shots -ZFight scans the faces lying in one plane over each other as drawn
# (RoyalIcePondZFight, <copy>/Logs/RoyalIcePondShots/zfight.txt); -ZFix the same with the pushes off, and writes the pushes,
# copied here to Assets/Resources/RoyalIcePond/zfix.txt (RoyalIcePondDressing.ZFix). After a model is exported again (or
# ip_lod.py make), run -ZFix again.
#   ./Tools/Run-RoyalIcePond.ps1 -Shots -ZFix -Pick zf_none
#   ./Tools/Run-RoyalIcePond.ps1 -Shots -ZFight -Pick zf_none
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$lock = Join-Path $Copy 'Temp/UnityLockfile'
function Test-CopyBusy {
    if (!(Test-Path -LiteralPath $lock)) { return $false }
    try { [System.IO.File]::Open($lock, 'Open', 'ReadWrite', 'None').Dispose(); return $false }
    catch { return $true }
}
$until = (Get-Date).AddMinutes($WaitMinutes)
while (Test-CopyBusy) {
    if ((Get-Date) -gt $until) { throw "A Unity has held the copy's lock ($lock) for over $WaitMinutes minutes: run again later." }
    Write-Host "Another Unity has the copy open ($lock); waiting..."
    Start-Sleep -Seconds 20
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
$unityLog = Join-Path $logs 'royalicepond_unity.log'
$method = if ($Shots) { 'ChessFight.PawnRush.Editor.RoyalIcePondPlayShots.RunBatch' } elseif ($Play) { 'ChessFight.PawnRush.Editor.RoyalIcePondPlayCheck.RunPlayBatch' } else { 'ChessFight.PawnRush.Editor.RoyalIcePondValidation.RunBatch' }
$arguments = @('-batchmode', '-projectPath', "`"$Copy`"", '-executeMethod', $method, '-logFile', "`"$unityLog`"")
if ($Shots -and $Pick) { $arguments += @('-ipShots', $Pick) }
if ($Shots -and $Grey) { $arguments += '-ipGrey' }
if ($Shots -and $NoLod) { $arguments += '-ipNoLod' }
if ($Shots -and $ZFight) { $arguments += '-ipZFight' }
if ($Shots -and $ZFix) { $arguments += '-ipZFix' }
Write-Host "Running $method in Unity (batch mode)..."
$started = Get-Date
$unity = Start-Process -FilePath (Join-Path $UnityEditor 'Unity.exe') -ArgumentList $arguments -Wait -PassThru
$report = if ($Shots) { Join-Path $logs 'RoyalIcePondShots/shots.txt' } else { Join-Path $logs ('RoyalIcePondValidation/' + $(if ($Play) { 'play.txt' } else { 'pond.txt' })) }
if ((Test-Path -LiteralPath $report) -and (Get-Item -LiteralPath $report).LastWriteTime -ge $started) {
    Get-Content -LiteralPath $report -Encoding UTF8
} else {
    Write-Host "No report from this run at $report; the end of Unity's log:"
    if (Test-Path -LiteralPath $unityLog) { Get-Content -LiteralPath $unityLog -Tail 40 -Encoding UTF8 }
}
$zfixMade = Join-Path $logs 'RoyalIcePondShots/zfix.txt'
if ($ZFix -and (Test-Path -LiteralPath $zfixMade) -and (Get-Item -LiteralPath $zfixMade).LastWriteTime -ge $started) {
    Copy-Item -LiteralPath $zfixMade -Destination (Join-Path $root 'Assets/Resources/RoyalIcePond/zfix.txt') -Force
    Write-Host 'zfix.txt copied to Assets/Resources/RoyalIcePond/zfix.txt'
}
Write-Host "Unity exit code $($unity.ExitCode); results in $(Join-Path $logs 'RoyalIcePondValidation'), Unity's log $unityLog"
exit $unity.ExitCode
