param(
    [string]$Copy = 'C:\유니티\ChessFight_TestCopy',
    [string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor',
    # files (repo paths) another session is still writing that do not compile yet: left out of the copy
    [string[]]$Leave = @(),
    # 12-18: pictures of the horses' dust instead (KnightStablesHorseMotion.RunDustBatch): <copy>/Logs/KnightStablesValidation/horse_dust_*.png
    [switch]$Dust
)
# R1072 12-18: how smoothly the knight stables' lunging horse and bucking knight move as the game poses them
# (KnightStablesHorseMotion.RunBatch: every bone every 1/120 s, the jolts listed) on the shared copy of the project, the way
# Run-KnightStables.ps1 brings it up to date. Results: <copy>/Logs/KnightStablesValidation/horse_motion.txt, Unity's log
# <copy>/Logs/horsemotion_unity.log. Exit 0: no jolts at a clip change.
#   ./Tools/Run-KnightStablesHorseMotion.ps1
#   ./Tools/Run-KnightStablesHorseMotion.ps1 -Leave Assets/Scripts/PawnRush/SomethingHalfWritten.cs
#   ./Tools/Run-KnightStablesHorseMotion.ps1 -Dust   (the dust pictures, before and now)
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
foreach ($f in $Leave) {
    foreach ($g in $f, "$f.meta") {
        $there = Join-Path $Copy $g
        if (Test-Path -LiteralPath $there) { Remove-Item -LiteralPath $there; Write-Host "Left out of the copy: $g" }
    }
}
foreach ($f in 'ilpp.pid', 'EditorInstance.json', 'ArtifactDB-lock', 'SourceAssetDB-lock') {
    Remove-Item -LiteralPath (Join-Path $Copy "Library/$f") -ErrorAction SilentlyContinue
}
$logs = Join-Path $Copy 'Logs'
New-Item -ItemType Directory -Path $logs -Force | Out-Null
$unityLog = Join-Path $logs 'horsemotion_unity.log'
$method = if ($Dust) { 'ChessFight.PawnRush.Editor.KnightStablesHorseMotion.RunDustBatch' } else { 'ChessFight.PawnRush.Editor.KnightStablesHorseMotion.RunBatch' }
$arguments = @('-batchmode', '-projectPath', "`"$Copy`"", '-executeMethod', $method, '-logFile', "`"$unityLog`"")
Write-Host "Running $method in Unity (batch mode)..."
$started = Get-Date
$unity = Start-Process -FilePath (Join-Path $UnityEditor 'Unity.exe') -ArgumentList $arguments -Wait -PassThru
$report = Join-Path $logs 'KnightStablesValidation/horse_motion.txt'
if ($Dust) {
    Get-ChildItem -LiteralPath (Join-Path $logs 'KnightStablesValidation') -Filter 'horse_dust_*.png' | Where-Object { $_.LastWriteTime -ge $started } | ForEach-Object { Write-Host "picture $($_.FullName)" }
    if ($unity.ExitCode -ne 0 -and (Test-Path -LiteralPath $unityLog)) { Get-Content -LiteralPath $unityLog -Tail 40 -Encoding UTF8 }
    Write-Host "Unity exit code $($unity.ExitCode); Unity's log $unityLog"
    exit $unity.ExitCode
}
if ((Test-Path -LiteralPath $report) -and (Get-Item -LiteralPath $report).LastWriteTime -ge $started) {
    Get-Content -LiteralPath $report -Encoding UTF8
} else {
    Write-Host "No report from this run at $report; the end of Unity's log:"
    if (Test-Path -LiteralPath $unityLog) { Get-Content -LiteralPath $unityLog -Tail 40 -Encoding UTF8 }
}
Write-Host "Unity exit code $($unity.ExitCode); report $report, Unity's log $unityLog"
exit $unity.ExitCode
