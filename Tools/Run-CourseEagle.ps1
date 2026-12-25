param(
    [string]$Copy = 'C:\유니티\ChessFight_TestCopy',
    [string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor',
    [string]$Only = '',
    [switch]$StandIn   # the old 1 m capsule rider instead of the player pawn
)
# R1131: the course eagles' check (독수리 구간 스킵) on a copy of this project, so the Editor can keep the original open
# (Run-KingsCabinet.ps1's way). Brings the copy up to date with this folder (never the copy's own Library), then runs
# CourseEagleCheck.RunBatch there in batch mode with a graphics device: every obstacle section's prefab in Play, its
# relief given, the eagles' ways planned from its colliders, a picture from above with the ways drawn on, the player
# pawn (RagdollPawn prefab; -StandIn for the old 1 m capsule) carried along each way, six chase-camera pictures, and a
# 30 fps flight film for the portrait gallery and the water garden (mp4 by ffmpeg). -Only <part of a prefab name> runs one section.
# Results: <copy>/Logs/CourseEagle (report.txt, ways.json, *.jpg), Unity's log <copy>/Logs/courseeagle_unity.log.
# Not a play test with people and not online.
#   ./Tools/Run-CourseEagle.ps1
#   ./Tools/Run-CourseEagle.ps1 -Only PortraitGallery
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
$unityLog = Join-Path $logs 'courseeagle_unity.log'
$method = 'ChessFight.PawnRush.Editor.CourseEagleCheck.RunBatch'
$arguments = @('-batchmode', '-projectPath', "`"$Copy`"", '-executeMethod', $method, '-logFile', "`"$unityLog`"")
if ($Only -ne '') { $arguments += @('-only', $Only) }
if ($StandIn) { $arguments += '-standin' }
Write-Host "Running $method in Unity (batch mode)..."
$started = Get-Date
$unity = Start-Process -FilePath (Join-Path $UnityEditor 'Unity.exe') -ArgumentList $arguments -Wait -PassThru
$report = Join-Path $logs 'CourseEagle/report.txt'
if ((Test-Path -LiteralPath $report) -and (Get-Item -LiteralPath $report).LastWriteTime -ge $started) {
    Get-Content -LiteralPath $report -Encoding UTF8
} else {
    Write-Host "No report from this run at $report; the end of Unity's log:"
    if (Test-Path -LiteralPath $unityLog) { Get-Content -LiteralPath $unityLog -Tail 40 -Encoding UTF8 }
}
# The flight films (<section>_video/f00001.jpg..., 30 fps): an mp4 each where ffmpeg is on PATH, else the frames stay.
$results = Join-Path $logs 'CourseEagle'
if (Test-Path -LiteralPath $results) {
    $ffmpeg = Get-Command ffmpeg -ErrorAction SilentlyContinue
    foreach ($dir in Get-ChildItem -LiteralPath $results -Directory -Filter '*_video') {
        if ($null -eq $ffmpeg) { Write-Host "No ffmpeg on PATH: $($dir.Name) stays JPG frames"; continue }
        $mp4 = Join-Path $results ($dir.Name + '.mp4')
        & $ffmpeg.Source -y -loglevel error -framerate 30 -i (Join-Path $dir.FullName 'f%05d.jpg') -c:v libx264 -preset veryfast -crf 20 -pix_fmt yuv420p $mp4
        if ($LASTEXITCODE -eq 0) { Write-Host "Film $mp4" } else { Write-Host "ffmpeg failed on $($dir.Name) ($LASTEXITCODE); the frames stay" }
    }
}
Write-Host "Unity exit code $($unity.ExitCode); results in $(Join-Path $logs 'CourseEagle'), Unity's log $unityLog"
exit $unity.ExitCode
