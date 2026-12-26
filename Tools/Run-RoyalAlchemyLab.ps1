param(
    [string]$Copy = 'C:\유니티\ChessFight_TestCopy',
    [string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor',
    [switch]$Play,
    [int]$WaitMinutes = 90
)
# R1122: the Royal Alchemy Lab's (왕실 연금술실) grey-box checks on the shared copy of this project, so the Editor can keep
# the original open (Run-KingsCabinet.ps1's way). Waits while another session's Unity holds the copy's lock (the four new-map
# sessions and main's share it; never closes it), brings the copy up to date with this folder (never the copy's own
# Library), then runs RoyalAlchemyLabValidation.RunBatch there in batch mode with a graphics device: Edit mode only - the
# section checks, what is there, which faces can be held, the worm's top-out, the floors and where the pipe circles put the
# pawns, the clock's functions, the forked pipes' draw, the way on screen measured with the game's camera (view.csv), and
# pictures with every device where the shared clock has it. With -Play it runs RoyalAlchemyLabPlayCheck.RunPlayBatch
# instead: the section in Play for 16 s with stand-ins the devices should or should not reach. Results:
# <copy>/Logs/RoyalAlchemyLabValidation (lab.txt, play.txt, view.csv, *.png), Unity's log <copy>/Logs/alchemylab_unity.log.
# Not a play test with people and not online.
#   ./Tools/Run-RoyalAlchemyLab.ps1
#   ./Tools/Run-RoyalAlchemyLab.ps1 -Play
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
$unityLog = Join-Path $logs 'alchemylab_unity.log'
$method = if ($Play) { 'ChessFight.PawnRush.Editor.RoyalAlchemyLabPlayCheck.RunPlayBatch' } else { 'ChessFight.PawnRush.Editor.RoyalAlchemyLabValidation.RunBatch' }
$arguments = @('-batchmode', '-projectPath', "`"$Copy`"", '-executeMethod', $method, '-logFile', "`"$unityLog`"")
Write-Host "Running $method in Unity (batch mode)..."
$started = Get-Date
$unity = Start-Process -FilePath (Join-Path $UnityEditor 'Unity.exe') -ArgumentList $arguments -Wait -PassThru
$report = Join-Path $logs ('RoyalAlchemyLabValidation/' + $(if ($Play) { 'play.txt' } else { 'lab.txt' }))
if ((Test-Path -LiteralPath $report) -and (Get-Item -LiteralPath $report).LastWriteTime -ge $started) {
    Get-Content -LiteralPath $report -Encoding UTF8
} else {
    Write-Host "No report from this run at $report; the end of Unity's log:"
    if (Test-Path -LiteralPath $unityLog) { Get-Content -LiteralPath $unityLog -Tail 40 -Encoding UTF8 }
}
Write-Host "Unity exit code $($unity.ExitCode); results in $(Join-Path $logs 'RoyalAlchemyLabValidation'), Unity's log $unityLog"
exit $unity.ExitCode
