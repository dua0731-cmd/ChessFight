param(
    [string]$Copy = 'C:\유니티\ChessFight_TestCopy',
    [string]$Sections = '',
    [string]$Games = '',
    [switch]$Cost,
    [switch]$Reveal,
    [switch]$Camera,
    [switch]$Falls,
    [switch]$Passages,
    [switch]$Film,
    [switch]$Signs,
    [string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor'
)
# R1178: the spaces at the end of the early and mid obstacle sections with the mini-games in them, seen and measured in Unity
# on a copy of this project, so the Editor can keep the original open (Run-CourseEagle.ps1's way). Brings the copy up to date
# with this folder (never the copy's own Library), then runs SectionCourtCheck.RunBatch there in batch mode with a graphics
# device: pictures under the game's light, brightness along the way, ms a frame against the mini-game's old room, the floor,
# the player pawn running through.
# Results: <copy>/Logs/SectionCourts (report.txt, sheet_early.jpg, sheet_mid.jpg, views_*.jpg, way_*.jpg, *.jpg), Unity's log
# <copy>/Logs/sectioncourts_unity.log. Not a play test with people and not online.
#   ./Tools/Run-SectionCourts.ps1                                every section with every mini-game
#   ./Tools/Run-SectionCourts.ps1 -Sections 1-1,2-1 -Games C,B   these only
#   ./Tools/Run-SectionCourts.ps1 -Copy .                        this folder itself (a clone nobody has open)
#   ./Tools/Run-SectionCourts.ps1 -Sections 2-1 -Games B -Cost   and what the frame's time goes on, thing by thing
#   ./Tools/Run-SectionCourts.ps1 -Camera                        no other checks: the follow camera behind a pawn over every seam (C9;
#                                                                pictures camera_*.jpg)
#   ./Tools/Run-SectionCourts.ps1 -Falls                         no other checks: the same camera while the pawn falls off an edge, in
#                                                                every obstacle section and the final room (C10; falls_*.jpg);
#                                                                -Sections 1-3,2-2: in these only
#   ./Tools/Run-SectionCourts.ps1 -Signs                         no other checks: the name boards' posts stand on the floor (C10; every
#                                                                court and every game once; pictures *_sign.jpg)
#   ./Tools/Run-SectionCourts.ps1 -Reveal                        no checks: the course reveal's ten mini-game pictures, taken in
#                                                                the courts (Logs/SectionCourts/reveal/<prefab>.jpg)
#   ./Tools/Run-SectionCourts.ps1 -Passages                      the passages behind the mini-games instead (R1192), all twelve;
#                                                                -Sections 2-1,3-5: into these courses only (into_*.jpg,
#                                                                way_into_*.jpg, sheet_passages.jpg)
#   ./Tools/Run-SectionCourts.ps1 -Film                          those same ways filmed behind a running pawn with the game's own
#                                                                camera (film_into_*.mp4): the courses a round draws, or -Sections
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$Copy = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Copy)
$itself = $Copy.TrimEnd('\', '/') -eq $root.TrimEnd('\', '/')
$lock = Join-Path $Copy 'Temp/UnityLockfile'
if (Test-Path -LiteralPath $lock) {
    try { [System.IO.File]::Open($lock, 'Open', 'ReadWrite', 'None').Dispose() }
    catch { throw "A Unity is still open on the copy ($lock is locked): close it or end the leftover Unity.exe, then run again." }
}
$skipDirs = @('.git', 'Temp', 'Logs', 'obj', '.vs', '.vscode')
$skipFiles = @('*.csproj', '*.sln', '*.slnx')
if ($itself) {
    Write-Host "Running in this folder itself: $Copy"
} elseif (!(Test-Path -LiteralPath (Join-Path $Copy 'Library'))) {
    Write-Host "Making the copy (first time, with the Library): $Copy"
    robocopy $root $Copy /MIR /XD @skipDirs /XF @skipFiles /R:1 /W:1 /MT:16 /NP /NFL /NDL | Out-Null
} else {
    Write-Host "Bringing the copy up to date: $Copy"
    robocopy $root $Copy /MIR /XD @($skipDirs + 'Library') /XF @skipFiles /R:1 /W:1 /MT:16 /NP /NFL /NDL | Out-Null
}
if (!$itself -and $LASTEXITCODE -ge 8) { throw "robocopy failed ($LASTEXITCODE)" }
# PITFALLS #53: a Library copied from the real project keeps that editor's process files.
foreach ($f in 'ilpp.pid', 'EditorInstance.json', 'ArtifactDB-lock', 'SourceAssetDB-lock') {
    Remove-Item -LiteralPath (Join-Path $Copy "Library/$f") -ErrorAction SilentlyContinue
}
$logs = Join-Path $Copy 'Logs'
New-Item -ItemType Directory -Path $logs -Force | Out-Null
$unityLog = Join-Path $logs 'sectioncourts_unity.log'
$method = 'ChessFight.PawnRush.Editor.SectionCourtCheck.RunBatch'
$arguments = @('-batchmode', '-projectPath', "`"$Copy`"", '-executeMethod', $method, '-logFile', "`"$unityLog`"")
if ($Sections) { $arguments += @('-courtSections', $Sections) }
if ($Games) { $arguments += @('-courtGames', $Games) }
if ($Cost) { $arguments += '-courtCost' }
if ($Reveal) { $arguments += '-courtReveal' }
if ($Camera) { $arguments += '-courtCamera' }
if ($Falls) { $arguments += '-courtFalls' }
if ($Passages) { $arguments += '-courtPassages' }
if ($Film) { $arguments += '-courtFilm' }
if ($Signs) { $arguments += '-courtSigns' }
Write-Host "Running $method in Unity (batch mode)..."
$started = Get-Date
$unity = Start-Process -FilePath (Join-Path $UnityEditor 'Unity.exe') -ArgumentList $arguments -Wait -PassThru
$report = Join-Path $logs 'SectionCourts/report.txt'
if ((Test-Path -LiteralPath $report) -and (Get-Item -LiteralPath $report).LastWriteTime -ge $started) {
    Get-Content -LiteralPath $report -Encoding UTF8
} else {
    Write-Host "No report from this run at $report; the end of Unity's log:"
    if (Test-Path -LiteralPath $unityLog) { Get-Content -LiteralPath $unityLog -Tail 40 -Encoding UTF8 }
}
Write-Host "Unity exit code $($unity.ExitCode); results in $(Join-Path $logs 'SectionCourts'), Unity's log $unityLog"
exit $unity.ExitCode
