param(
    [string]$Copy = 'C:\유니티\ChessFight_TestCopy',
    [string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor'
)
# R982: the grand banquet hall's cost probe (Tools/BanquetCostProbe/BanquetCostProbe.cs) on a copy of this project, so the
# open Editor keeps the original: the hall built in Play by the course prefab test, then the scripts' time a frame with
# the camera in the hall and far from it, every show on, off and each kind off in turn, and the tablecloth's sheets moved
# one by one at three moments of the trick. Brings the copy up to date as Tools/SectionLightProbe does (never the copy's
# own Library), puts the probe into <copy>/Assets/BanquetCostProbe/Editor with its own editor assembly and runs it in
# batch mode. Results: <copy>/Logs/BanquetCostProbe/report.txt. Times are the Editor's on this PC - for comparing.
$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$lock = Join-Path $Copy 'Temp/UnityLockfile'
if (Test-Path -LiteralPath $lock) {
    try { [System.IO.File]::Open($lock, 'Open', 'ReadWrite', 'None').Dispose() }
    catch { throw "A Unity is still open on the copy ($lock is locked): close it or end the leftover Unity.exe, then run again." }
}
$skipDirs = @('.git', 'Temp', 'Logs', 'obj', '.vs', '.vscode', 'Library', 'UserSettings')
$skipFiles = @('*.csproj', '*.sln', '*.slnx', '*.blend', '*.blend1')
Write-Host "Bringing the copy up to date: $Copy"
# /E, not /MIR: the copy is shared with other sessions' probes (their files under the copy's Assets stay).
robocopy $root $Copy /E /XD @skipDirs /XF @skipFiles /R:1 /W:1 /MT:16 /NP /NFL /NDL | Out-Null
if ($LASTEXITCODE -ge 8) { throw "robocopy failed ($LASTEXITCODE)" }
foreach ($f in 'ilpp.pid', 'EditorInstance.json', 'ArtifactDB-lock', 'SourceAssetDB-lock') {
    Remove-Item -LiteralPath (Join-Path $Copy "Library/$f") -ErrorAction SilentlyContinue
}
Remove-Item -LiteralPath (Join-Path $Copy 'Temp/UnityLockfile') -ErrorAction SilentlyContinue
$probe = Join-Path $Copy 'Assets/BanquetCostProbe/Editor'
New-Item -ItemType Directory -Path $probe -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'BanquetCostProbe.cs') -Destination $probe -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'ChessFight.BanquetCostProbe.Editor.asmdef') -Destination $probe -Force
$logs = Join-Path $Copy 'Logs'
New-Item -ItemType Directory -Path $logs -Force | Out-Null
Remove-Item -LiteralPath (Join-Path $logs 'BanquetCostProbe') -Recurse -ErrorAction SilentlyContinue
$unityLog = Join-Path $logs 'banquet_cost_probe_unity.log'
$arguments = @('-batchmode', '-projectPath', "`"$Copy`"", '-executeMethod', 'ChessFight.PawnRush.Editor.BanquetCostProbe.RunPlayBatch',
               '-logFile', "`"$unityLog`"")
Write-Host "Running the banquet cost probe in Unity (batch mode)..."
$unity = Start-Process -FilePath (Join-Path $UnityEditor 'Unity.exe') -ArgumentList $arguments -Wait -PassThru
Get-Content -LiteralPath (Join-Path $logs 'BanquetCostProbe/report.txt') -ErrorAction SilentlyContinue
Write-Host "Unity exit code $($unity.ExitCode); results in $(Join-Path $logs 'BanquetCostProbe')"
exit $unity.ExitCode
