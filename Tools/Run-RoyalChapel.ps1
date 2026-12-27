param(
    [Parameter(Mandatory = $true)][ValidateSet('ValidateEdit', 'Validate', 'Bots', 'Jet', 'Pins', 'Waves', 'Walls')][string]$What,
    [string]$Copy = 'C:\유니티\ChessFight_TestCopy',
    [string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor',
    [switch]$NoCapture,
    [int]$Bots = 12,
    [int]$Seconds = 300,
    [int]$Runs = 2,
    [int]$Seed = 7,
    [int]$From = 0,
    [int]$Split = 0,
    [int]$Until = 0,
    [int]$PinSeconds = 15,
    [string]$Views = ''
)
# R1186: the Royal Chapel's (왕실 예배당) checks on a copy of this project, so the Editor can keep the original open. Brings
# the copy up to date with this folder (robocopy: the first time everything with the Library, later only what changed and
# never the copy's own Library, nor its UserSettings, the window layout of whoever opens it), then runs one of them in
# batch mode there with a graphics device (pictures):
#   -What ValidateEdit  RoyalChapelValidation.RunEditBatch: the prefab, the chapel built in Edit mode, E1-E7 and the
#                       section checks (SectionValidator)
#   -What Validate      RoyalChapelValidation.RunPlayBatch: the chapel alone in Play Mode, every device set off and
#                       watched, P1-P10 and the pictures; -Views stair takes only those whose names begin so
#   -What Bots          RoyalChapelBotTest.RunBatch: -Bots bots (12) run the chapel for up to -Seconds (300) a run, -Runs
#                       runs (2) with -Seed (7) and one more each run, from checkpoint -From (0: the entry); -Split 5 starts
#                       half of them from checkpoint 5 (the nave), so a run of 100 s measures both halves of the course;
#                       -Until n: whoever gets to checkpoint n is through (-From 1 -Until 3: the two stairs alone, half of them on each)
#   -What Jet           the same test, no run: five pawns dropped into the font's water one after another, each one life, the
#                       fifth sends the angel's jet up; then pawns put round the angel as its jet comes (standing, against its
#                       plinth, running, diving, knocked down, twelve at once), where it puts each down; a minute of play
#   -What Pins          the same test, no run: -Bots bots go down the votive candles again and again, -PinSeconds (15) for each of
#                       the six patterns of empty sockets: how long, how often thrown, how many end in a socket; three minutes
#   -What Waves         the same test, no run: pawns put on the stairs stand, run, jump and dive as a wave comes and stand two and
#                       three to a shell: whom it takes, how far down and how long after they stand again; three minutes of play
#   -What Walls         the same test, no run: pawns are put on dishes about to go through the font's walls of water and on the
#                       inner ring that goes round them: whom a wall takes, to which side it throws them
# -NoCapture: no pictures. Every batch method exits by itself (never -quit). Results: <copy>/Logs/RoyalChapelValidation
# (chapel.txt, the last run; chapel_edit.txt and chapel_play.txt each mode's last; *.png), <copy>/Logs/RoyalChapelBots
# (bots.txt), Unity's log <copy>/Logs/royalchapel_unity.log. Not a play test with people and not online.
#   ./Tools/Run-RoyalChapel.ps1 -What ValidateEdit
#   ./Tools/Run-RoyalChapel.ps1 -What Validate
#   ./Tools/Run-RoyalChapel.ps1 -What Bots
#   ./Tools/Run-RoyalChapel.ps1 -What Bots -Split 5 -Runs 1 -Seconds 100
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
# A Unity still open on the copy (the Editor, or a batch run that never exited) holds its lock file and would refuse this
# run, or the copy would change under it: stop here instead.
$lock = Join-Path $Copy 'Temp/UnityLockfile'
if (Test-Path -LiteralPath $lock) {
    try { [System.IO.File]::Open($lock, 'Open', 'ReadWrite', 'None').Dispose() }
    catch { throw "A Unity is still open on the copy ($lock is locked): close it or end the leftover Unity.exe, then run again." }
}
$skipDirs = @('.git', 'Temp', 'Logs', 'obj', '.vs', '.vscode', 'UserSettings')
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
$logs = Join-Path $Copy 'Logs'
New-Item -ItemType Directory -Path $logs -Force | Out-Null
$unityLog = Join-Path $logs 'royalchapel_unity.log'
$results = 'RoyalChapelValidation'
$reportName = 'chapel.txt'
$extra = @()
switch ($What) {
    'ValidateEdit' { $method = 'RoyalChapelValidation.RunEditBatch' }
    'Validate' {
        $method = 'RoyalChapelValidation.RunPlayBatch'
        if ($NoCapture) { $extra += '-chapelNoCapture' }
        if ($Views) { $extra += @('-chapelViews', $Views) }
    }
    'Jet' {
        $method = 'RoyalChapelBotTest.RunBatch'
        $results = 'RoyalChapelBots'
        $reportName = 'bots.txt'
        $extra += @('-chapelJet', '-chapelNoCapture', '-chapelSeed', "$Seed")
    }
    'Waves' {
        $method = 'RoyalChapelBotTest.RunBatch'
        $results = 'RoyalChapelBots'
        $reportName = 'bots.txt'
        $extra += @('-chapelWaves', '-chapelSeed', "$Seed")
        if ($NoCapture) { $extra += '-chapelNoCapture' }
    }
    'Walls' {
        $method = 'RoyalChapelBotTest.RunBatch'
        $results = 'RoyalChapelBots'
        $reportName = 'bots.txt'
        $extra += @('-chapelWalls', '-chapelSeed', "$Seed")
        if ($NoCapture) { $extra += '-chapelNoCapture' }
    }
    'Pins' {
        $method = 'RoyalChapelBotTest.RunBatch'
        $results = 'RoyalChapelBots'
        $reportName = 'bots.txt'
        $extra += @('-chapelPins', '-chapelBots', "$Bots", '-chapelSeconds', "$PinSeconds", '-chapelSeed', "$Seed")
        if ($NoCapture) { $extra += '-chapelNoCapture' }
    }
    'Bots' {
        $method = 'RoyalChapelBotTest.RunBatch'
        $results = 'RoyalChapelBots'
        $reportName = 'bots.txt'
        $extra += @('-chapelBots', "$Bots", '-chapelSeconds', "$Seconds", '-chapelRuns', "$Runs", '-chapelSeed', "$Seed", '-chapelFrom', "$From", '-chapelSplit', "$Split", '-chapelUntil', "$Until")
        if ($NoCapture) { $extra += '-chapelNoCapture' }
    }
}
$arguments = @('-batchmode', '-projectPath', "`"$Copy`"", '-executeMethod', "ChessFight.PawnRush.Editor.$method") + $extra +
             @('-logFile', "`"$unityLog`"")
Write-Host "Running $method in Unity (batch mode)..."
$started = Get-Date
# PITFALLS #123 (R958): Start-Process -Wait also waits for the children a batch Unity leaves behind (its licensing
# client), and then never returns. Wait for Unity itself only.
$unity = Start-Process -FilePath (Join-Path $UnityEditor 'Unity.exe') -ArgumentList $arguments -PassThru
$null = $unity.Handle
$unity.WaitForExit()
$report = Join-Path $logs "$results/$reportName"
# Only this run's report: a run that never got to its checks (a compile error, say) leaves the last one standing.
if ((Test-Path -LiteralPath $report) -and (Get-Item -LiteralPath $report).LastWriteTime -ge $started) {
    Get-Content -LiteralPath $report -Tail 60 -Encoding UTF8
} else {
    Write-Host "No report from this run at $report; the end of Unity's log:"
    if (Test-Path -LiteralPath $unityLog) { Get-Content -LiteralPath $unityLog -Tail 60 -Encoding UTF8 }
}
Write-Host "Unity exit code $($unity.ExitCode); results in $(Join-Path $logs $results), Unity's log $unityLog"
exit $unity.ExitCode
