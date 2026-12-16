param(
    [string]$Copy = 'C:\유니티\ChessFight_TestCopy',
    [string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor',
    [switch]$Play
)
# R1111: the King's cabinet's (국왕 집무실) grey-box checks on a copy of this project, so the Editor can keep the original
# open (the kitchen's way, Run-RoyalKitchen.ps1). Brings the copy up to date with this folder (never the copy's own
# Library), then runs KingsCabinetValidation.RunBatch there in batch mode with a graphics device: Edit mode only - the
# section checks, what is there, which faces can be held, the top-outs (the loft wall, the re-sort bins' sides), floors
# that come and go, the clock's functions at their marked times, the flings' and throws' arcs, the baskets' pulls and
# draw, and 15 pictures with every device where the shared clock has it. With -Play it runs
# KingsCabinetPlayCheck.RunPlayBatch instead: the section in Play for 15 s with stand-ins the devices should or should not
# reach. Results: <copy>/Logs/KingsCabinetValidation (cabinet.txt, play.txt, *.png), Unity's log
# <copy>/Logs/kingscabinet_unity.log. Not a play test with people and not online. Another session's check on the same copy
# holds its lock: this one then stops before touching the copy.
#   ./Tools/Run-KingsCabinet.ps1
#   ./Tools/Run-KingsCabinet.ps1 -Play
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
$unityLog = Join-Path $logs 'kingscabinet_unity.log'
$method = if ($Play) { 'ChessFight.PawnRush.Editor.KingsCabinetPlayCheck.RunPlayBatch' } else { 'ChessFight.PawnRush.Editor.KingsCabinetValidation.RunBatch' }
$arguments = @('-batchmode', '-projectPath', "`"$Copy`"", '-executeMethod', $method, '-logFile', "`"$unityLog`"")
Write-Host "Running $method in Unity (batch mode)..."
$started = Get-Date
$unity = Start-Process -FilePath (Join-Path $UnityEditor 'Unity.exe') -ArgumentList $arguments -Wait -PassThru
$report = Join-Path $logs ('KingsCabinetValidation/' + $(if ($Play) { 'play.txt' } else { 'cabinet.txt' }))
if ((Test-Path -LiteralPath $report) -and (Get-Item -LiteralPath $report).LastWriteTime -ge $started) {
    Get-Content -LiteralPath $report -Encoding UTF8
} else {
    Write-Host "No report from this run at $report; the end of Unity's log:"
    if (Test-Path -LiteralPath $unityLog) { Get-Content -LiteralPath $unityLog -Tail 40 -Encoding UTF8 }
}
Write-Host "Unity exit code $($unity.ExitCode); results in $(Join-Path $logs 'KingsCabinetValidation'), Unity's log $unityLog"
exit $unity.ExitCode
