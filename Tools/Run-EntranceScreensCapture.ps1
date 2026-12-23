# R1147: pictures of the entrance screens (a room a player made, Pawn Rush's course reveal, Sword Fight's piece pick) on
# the project copy, so the open Editor is left alone (the AI's own look at the layout, not a user check). Brings the copy up
# to date first as Run-LobbyTabsCapture.ps1 does, then runs EntranceScreensCapture.RunPlayBatch in batch Unity.
# Results: <copy>/Logs/EntranceScreens/<language>/*.png and entrance.txt.
# -Language "ko,en,zh-Hans,ru" one folder each; "ko@1280x536" a window of that shape. -Only "room,reveal,sword" whole groups.
param([string]$Language = 'ko', [string]$Only = '', [int]$WaitMinutes = 60)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$Copy = 'C:\유니티\ChessFight_TestCopy'
$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor'
# One check at a time on the copy, from bringing it up to date to the end: the same lock as Run-RoyalMenagerie.ps1's.
$turn = New-Object System.Threading.Mutex($false, ('ChessFightCheck_' + ($Copy.ToLowerInvariant() -replace '[^0-9a-z]', '_')))
try { $mine = $turn.WaitOne([TimeSpan]::FromMinutes($WaitMinutes)) } catch [System.Threading.AbandonedMutexException] { $mine = $true }
if (!$mine) { throw "Another check still has its turn on $Copy after $WaitMinutes minutes." }
$until = (Get-Date).AddMinutes($WaitMinutes)
while (@(Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" | Where-Object { $_.CommandLine -and $_.CommandLine.Contains($Copy) }).Count -gt 0) {
    if ((Get-Date) -gt $until) { throw "A Unity still runs on the copy after $WaitMinutes minutes." }
    Start-Sleep -Seconds 3
}
$skipDirs = @('.git', 'Temp', 'Logs', 'obj', '.vs', '.vscode', 'Library', 'UserSettings', (Join-Path $root 'Builds'), (Join-Path $Copy 'Builds'))
$skipFiles = @('*.csproj', '*.sln', '*.slnx', '*.blend', '*.blend1')
Write-Host "Bringing the copy up to date: $Copy"
robocopy $root $Copy /MIR /XD @skipDirs /XF @skipFiles /R:1 /W:1 /MT:16 /NP /NFL /NDL | Out-Null
if ($LASTEXITCODE -ge 8) { throw "robocopy failed ($LASTEXITCODE)" }
foreach ($f in 'ilpp.pid', 'EditorInstance.json', 'ArtifactDB-lock', 'SourceAssetDB-lock') {
    Remove-Item -LiteralPath (Join-Path $Copy "Library/$f") -ErrorAction SilentlyContinue
}
Remove-Item -LiteralPath (Join-Path $Copy 'Temp/UnityLockfile') -ErrorAction SilentlyContinue
$logs = Join-Path $Copy 'Logs'
New-Item -ItemType Directory -Path $logs -Force | Out-Null
Remove-Item -LiteralPath (Join-Path $logs 'EntranceScreens') -Recurse -ErrorAction SilentlyContinue
$unityLog = Join-Path $logs 'entrance_screens_unity.log'
$arguments = @('-batchmode', '-projectPath', "`"$Copy`"", '-executeMethod', 'ChessFight.PawnRush.Editor.EntranceScreensCapture.RunPlayBatch', '-logFile', "`"$unityLog`"")
if ($Language) { $arguments += @('-captureLanguage', $Language) }
if ($Only) { $arguments += @('-captureOnly', $Only) }
Write-Host 'Capturing the entrance screens in Unity (batch mode, Play)...'
$unity = Start-Process -FilePath (Join-Path $UnityEditor 'Unity.exe') -ArgumentList $arguments -PassThru
$null = $unity.Handle   # kept, or ExitCode reads empty (not -Wait: that waits for the compiler's server too)
$unity.WaitForExit()
Write-Host "Unity exit code $($unity.ExitCode)"
Get-Content -LiteralPath (Join-Path $logs 'EntranceScreens/entrance.txt') -ErrorAction SilentlyContinue
exit $unity.ExitCode
