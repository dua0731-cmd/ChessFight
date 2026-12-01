param(
    [string]$Copy = 'C:\유니티\ChessFight_BishopCopy',
    [string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor'
)
# R953: the bishop emotes' checks on a copy of this project (Run-PracticeYard.ps1's way), so the Editor can keep the
# original open: BishopEmoteCheck.RunBatch loads every emote's model, clip, bones, sounds and shader, then plays each
# emote on a white and a black bishop in Play Mode and saves pictures.
# Results: <copy>/Logs/BishopEmoteCheck (assets.txt, emotes.txt, *.png), Unity's log <copy>/Logs/bishop_emote_unity.log.
#   ./Tools/Run-BishopEmotes.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$lock = Join-Path $Copy 'Temp/UnityLockfile'
if (Test-Path -LiteralPath $lock) {
    try { [System.IO.File]::Open($lock, 'Open', 'ReadWrite', 'None').Dispose() }
    catch { throw "A Unity is still open on the copy ($lock is locked): close it or wait for the other run, then run again." }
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
foreach ($f in 'ilpp.pid', 'EditorInstance.json', 'ArtifactDB-lock', 'SourceAssetDB-lock') {
    Remove-Item -LiteralPath (Join-Path $Copy "Library/$f") -ErrorAction SilentlyContinue
}
$logs = Join-Path $Copy 'Logs'
New-Item -ItemType Directory -Path $logs -Force | Out-Null
$unityLog = Join-Path $logs 'bishop_emote_unity.log'
$arguments = @('-batchmode', '-projectPath', "`"$Copy`"", '-executeMethod', 'ChessFight.RagdollLab.Editor.BishopEmoteCheck.RunBatch',
    '-logFile', "`"$unityLog`"")
Write-Host 'Running BishopEmoteCheck.RunBatch in Unity (batch mode)...'
$started = Get-Date
$unity = Start-Process -FilePath (Join-Path $UnityEditor 'Unity.exe') -ArgumentList $arguments -Wait -PassThru
foreach ($name in 'assets.txt', 'emotes.txt') {
    $report = Join-Path $logs "BishopEmoteCheck/$name"
    if ((Test-Path -LiteralPath $report) -and (Get-Item -LiteralPath $report).LastWriteTime -ge $started) {
        Get-Content -LiteralPath $report -Encoding UTF8
    } else { Write-Host "No $name from this run." }
}
if (Test-Path -LiteralPath $unityLog) { Select-String -LiteralPath $unityLog -Pattern 'error CS' | Select-Object -First 20 -ExpandProperty Line }
Write-Host "Unity exit code $($unity.ExitCode); results in $(Join-Path $logs 'BishopEmoteCheck'), Unity's log $unityLog"
exit $unity.ExitCode
