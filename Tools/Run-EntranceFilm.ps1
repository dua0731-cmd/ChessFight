# R1148: films of everything from the match found to the start in both modes (EntranceFilm), on the project copy so the open
# Editor is left alone. Results: <copy>/Logs/EntranceFilm/<part>.mp4, every fifteenth picture beside it, film.txt.
# -Parts "pawn_screens,pawn_match,sword_screens,sword_match": only these.
param([string]$Parts = 'pawn_screens,pawn_match,sword_screens,sword_match', [int]$WaitMinutes = 60)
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
$unityLog = Join-Path $logs 'entrance_film_unity.log'
$arguments = @('-batchmode', '-projectPath', "`"$Copy`"", '-executeMethod', 'ChessFight.PawnRush.Editor.EntranceFilm.RunPlayBatch', '-logFile', "`"$unityLog`"", '-filmParts', $Parts)
Write-Host 'Filming in Unity (batch mode, Play)...'
$unity = Start-Process -FilePath (Join-Path $UnityEditor 'Unity.exe') -ArgumentList $arguments -PassThru
$null = $unity.Handle   # kept, or ExitCode reads empty (not -Wait: that waits for the compiler's server too)
$unity.WaitForExit()
Write-Host "Unity exit code $($unity.ExitCode)"
Get-Content -LiteralPath (Join-Path $logs 'EntranceFilm/film.txt') -ErrorAction SilentlyContinue
exit $unity.ExitCode
