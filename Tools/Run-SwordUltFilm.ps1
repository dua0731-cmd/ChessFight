param(
    [string]$Copy = 'C:\유니티\ChessFight_TestCopy',
    [string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor',
    [string]$After = '',
    [string]$Views = 'player,top,side',
    [string]$Pieces = 'King',
    [switch]$Rush,
    [string]$Out = '',
    [int]$WaitMinutes = 60
)
# 2027-01-01 (R1028, the ultimates drawn again to match the skills): films the king's walk of Sword Fight moment by moment
# (SwordUltFilmCheck -> SwordUltFilmProbe) on a copy of this project, so the Editor can keep the original open. Brings the
# copy up to date with this folder (robocopy: never the copy's own Library), then plays the skill test on the match's board
# alone in batch mode there with a graphics device. Results: <copy>/Logs/SwordUltFilm (<view>_1cast · _2wave · _3end.png, every
# picture large as .jpg, report.txt), Unity's log <copy>/Logs/swordultfilm_unity.log. Exit code 0 when nothing failed.
# Pictures only, not a play test with people, not online.
#   ./Tools/Run-SwordUltFilm.ps1 [-Pieces King,Bishop,Rook,Knight] [-Views player,top,side,foe,train] [-Out <folder>]
# -Rush: Pawn Rush's own ultimates of the -Pieces instead (RushKingFilmProbe, Logs/RushKingFilm): the drawing is shared and must not change there.
# -After <script>: run on the copy (its folder as the one argument) once it is up to date - a draft laid over it. -Out: the results copied there.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
# One check at a time on the copy (its name is every newer Run-*.ps1's).
$turn = New-Object System.Threading.Mutex($false, ('ChessFightCheck_' + ($Copy.ToLowerInvariant() -replace '[^0-9a-z]', '_')))
try { $mine = $turn.WaitOne([TimeSpan]::FromMinutes($WaitMinutes)) } catch [System.Threading.AbandonedMutexException] { $mine = $true }
if (!$mine) { throw "Another check still has the copy after $WaitMinutes minutes." }
try {
# A Unity still open on the copy (the Editor, or a batch run that never exited) holds its lock file and would refuse this
# run, or the copy would change under it: stop here instead.
$lock = Join-Path $Copy 'Temp/UnityLockfile'
if (Test-Path -LiteralPath $lock) {
    try { [System.IO.File]::Open($lock, 'Open', 'ReadWrite', 'None').Dispose() }
    catch { throw "A Unity is still open on the copy ($lock is locked): close it or end the leftover Unity.exe, then run again." }
}
$skipDirs = @('.git', 'Temp', 'Logs', 'Builds', 'obj', '.vs', '.vscode')   # (Builds: what others left in the copy's stays)
$skipFiles = @('*.csproj', '*.sln', '*.slnx')
if (!(Test-Path -LiteralPath (Join-Path $Copy 'Library'))) {
    Write-Host "Making the copy (first time, with the Library): $Copy"
    robocopy $root $Copy /MIR /XD @skipDirs /XF @skipFiles /R:1 /W:1 /MT:16 /NP /NFL /NDL | Out-Null
} else {
    Write-Host "Bringing the copy up to date: $Copy"
    robocopy $root $Copy /MIR /XD @($skipDirs + 'Library') /XF @skipFiles /R:1 /W:1 /MT:16 /NP /NFL /NDL | Out-Null
}
if ($LASTEXITCODE -ge 8) { throw "robocopy failed ($LASTEXITCODE)" }
# PITFALLS #53 (R719): a Library copied from the real project keeps that editor's process files, and the copy's Unity
# would take its IL post-processing runner for a leftover and kill it. They are the open editor's, never the copy's.
foreach ($f in 'ilpp.pid', 'EditorInstance.json', 'ArtifactDB-lock', 'SourceAssetDB-lock') {
    Remove-Item -LiteralPath (Join-Path $Copy "Library/$f") -ErrorAction SilentlyContinue
}
if ($After) { & $After $Copy; if ($LASTEXITCODE) { throw "$After failed ($LASTEXITCODE)" } }
$logs = Join-Path $Copy 'Logs'
$film = if ($Rush) { 'RushKingFilm' } else { 'SwordUltFilm' }
$method = 'ChessFight.RagdollLab.Editor.SwordUltFilmCheck.' + $(if ($Rush) { 'RunRushBatch' } else { 'RunPlayBatch' })
New-Item -ItemType Directory -Path $logs -Force | Out-Null
$unityLog = Join-Path $logs 'swordultfilm_unity.log'
$arguments = @('-batchmode', '-projectPath', "`"$Copy`"", '-executeMethod', $method,
               '-logFile', "`"$unityLog`"")
Write-Host "Running $method in Unity (batch mode)..."
$started = Get-Date
$arguments += if ($Rush) { @('-ultpieces', $Pieces) } else { @('-ultviews', $Views, '-ultpieces', $Pieces) }
# (Not -Wait: that waits for the compiler servers Unity leaves running too, and never came back after a compile error.)
$unity = Start-Process -FilePath (Join-Path $UnityEditor 'Unity.exe') -ArgumentList $arguments -PassThru
$null = $unity.Handle   # kept, or the exit code is lost
$unity.WaitForExit()
$report = Join-Path $logs "$film/report.txt"
# Only this run's report: a run that never got to its checks (a compile error, say) leaves the last one standing.
if ((Test-Path -LiteralPath $report) -and (Get-Item -LiteralPath $report).LastWriteTime -ge $started) {
    Get-Content -LiteralPath $report -Encoding UTF8
} else {
    Write-Host "No report from this run at $report; the end of Unity's log:"
    if (Test-Path -LiteralPath $unityLog) { Get-Content -LiteralPath $unityLog -Tail 60 -Encoding UTF8 }
}
Write-Host "Unity exit code $($unity.ExitCode); results in $(Join-Path $logs $film), Unity's log $unityLog"
$code = $unity.ExitCode
if ($Out) {
    New-Item -ItemType Directory -Path $Out -Force | Out-Null
    Get-ChildItem -LiteralPath (Join-Path $logs $film) -File | Where-Object { $_.LastWriteTime -ge $started } | Copy-Item -Destination $Out -Force
}
} finally { $turn.ReleaseMutex() }
exit $code
