param(
    [string]$Copy = 'C:\유니티\ChessFight_TestCopy',
    [string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor',
    [string]$Maps = '',
    [int]$Pictures = 10,
    [switch]$Old,
    [switch]$NoBlockers,
    [int]$WaitMinutes = 60
)
# 12-16 (the user: "나이트 마구간 왕궁 주방 시계탑 연무뜰 벽이랑 기물이 가까울 때 카메라가 뚫리는 것 조사 하고 뚫리는 부분이 있으면 고쳐";
# R1072 · R1080 · R1097 · R1098): where the follow camera comes so close to a drawn model, or into it, that the player sees
# through the wall, on the four new maps - PawnRushCameraClip in Play on the shared copy (every Run-*.ps1's). Waits while
# another session's Unity has the copy open (Temp/UnityLockfile), up to -WaitMinutes. Results: <copy>/Logs/CameraClip
# (clip.txt, <map>.txt / .csv / *.png), Unity's log <copy>/Logs/cameraclip_unity.log. Offline, nobody in it.
#   ./Tools/Run-CameraClip.ps1                          (all four maps)
#   ./Tools/Run-CameraClip.ps1 -Maps KnightStables,RoyalKitchen -Pictures 6
#   ./Tools/Run-CameraClip.ps1 -Old                     (the camera before 12-16, to compare)
#   ./Tools/Run-CameraClip.ps1 -NoBlockers              (without the camera-only shells, to compare)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$lock = Join-Path $Copy 'Temp/UnityLockfile'
$until = (Get-Date).AddMinutes($WaitMinutes)
while (Test-Path -LiteralPath $lock) {
    try { [System.IO.File]::Open($lock, 'Open', 'ReadWrite', 'None').Dispose(); break }
    catch {
        if ((Get-Date) -gt $until) { throw "A Unity is still open on the copy ($lock is locked) after $WaitMinutes minutes." }
        Write-Host "The copy is in use by another Unity ($lock); waiting..."
        Start-Sleep -Seconds 20
    }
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
$unityLog = Join-Path $logs 'cameraclip_unity.log'
$method = 'ChessFight.PawnRush.Editor.PawnRushCameraClip.RunBatch'
$arguments = @('-batchmode', '-projectPath', "`"$Copy`"", '-executeMethod', $method, '-logFile', "`"$unityLog`"", '-ccPictures', "$Pictures")
if ($Maps) { $arguments += @('-ccMaps', $Maps) }
if ($Old) { $arguments += '-ccOld' }
if ($NoBlockers) { $arguments += '-ccNoBlockers' }
Write-Host "Running $method in Unity (batch mode, Play)..."
$started = Get-Date
$unity = Start-Process -FilePath (Join-Path $UnityEditor 'Unity.exe') -ArgumentList $arguments -Wait -PassThru
$report = Join-Path $logs 'CameraClip/clip.txt'
if ((Test-Path -LiteralPath $report) -and (Get-Item -LiteralPath $report).LastWriteTime -ge $started) {
    Get-Content -LiteralPath $report -Encoding UTF8 -Tail 40
} else {
    Write-Host "No report from this run at $report; the end of Unity's log:"
    if (Test-Path -LiteralPath $unityLog) { Get-Content -LiteralPath $unityLog -Tail 40 -Encoding UTF8 }
}
Write-Host "Unity exit code $($unity.ExitCode); results in $(Join-Path $logs 'CameraClip'), Unity's log $unityLog"
exit $unity.ExitCode
