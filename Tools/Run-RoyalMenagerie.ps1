param(
    [string]$Copy = 'C:\유니티\ChessFight_TestCopy',
    [string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor',
    [switch]$Play,
    [switch]$Dump,
    [switch]$ZFight,
    [switch]$ZFix,
    [switch]$Outside,
    [switch]$Online,
    [string[]]$Leave = @(),
    [string]$Over = '',
    [int]$WaitMinutes = 40,
    [string]$Out = ''
)
# R1121: the royal menagerie's (왕실 동물원) grey-box checks on a copy of this project, so the Editor can keep the original
# open (Run-KingsCabinet.ps1's way). Brings the copy up to date with this folder (never the copy's own Library), then runs
# RoyalMenagerieValidation.RunBatch there in batch mode with a graphics device: Edit mode only - the section checks, what is
# there, the animals' clock, floors under the way and the drops, which faces can be held, the net's top-out, the way seen
# from the game camera (sight.txt: the skill's 70 % / 15 % rule and the landmarks) and pictures with every animal where the
# shared clock has it. With -Play it runs RoyalMenageriePlayCheck.RunPlayBatch instead: the section in Play for 15 s with
# stand-ins the animals should or should not reach. Results: <copy>/Logs/RoyalMenagerieValidation (menagerie.txt,
# sight.txt, play.txt, *.png), Unity's log <copy>/Logs/royalmenagerie_unity.log. Not a play test with people and not online.
# Another session's check on the same copy holds its lock: this one waits for it (up to -WaitMinutes), then goes on.
# -Leave: file name patterns left out of the copy (and taken out of it) - other sessions' scripts that do not compile
# right now, e.g. -Leave 'RoyalJewelWorkshop*','RoyalAlchemyLab*','RoyalIcePond*'.
#   ./Tools/Run-RoyalMenagerie.ps1
#   ./Tools/Run-RoyalMenagerie.ps1 -Play
# -Dump (map production, 12-21): RoyalMenagerieBlockoutDump.RunBatch instead - the grey-box written for Blender, copied
# back here as ArtSource/PawnRush/RoyalMenagerieModels/rm_blockout.json.
#   ./Tools/Run-RoyalMenagerie.ps1 -Dump
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
# 12-22 (several sessions, one copy): one run at a time from bringing the copy up to date to copying the results out - Unity's
# own lock only covers Unity itself. -Out <folder>: this run's reports, pictures and log copied there before the next run may
# overwrite them. Other programs' runs wait here (up to -WaitMinutes).
$turn = New-Object System.Threading.Mutex($false, ('ChessFightCheck_' + ($Copy.ToLowerInvariant() -replace '[^0-9a-z]', '_')))
try { $mine = $turn.WaitOne([TimeSpan]::FromMinutes($WaitMinutes)) } catch [System.Threading.AbandonedMutexException] { $mine = $true }
if (!$mine) { throw "Another check still has its turn on $Copy after $WaitMinutes minutes." }
$lock = Join-Path $Copy 'Temp/UnityLockfile'
$until = (Get-Date).AddMinutes($WaitMinutes)
while (Test-Path -LiteralPath $lock) {
    try { [System.IO.File]::Open($lock, 'Open', 'ReadWrite', 'None').Dispose(); break }
    catch {
        if ((Get-Date) -gt $until) { throw "A Unity is still open on the copy ($lock is locked) after $WaitMinutes minutes." }
        Write-Host "The copy is in use by another check ($lock is locked): waiting..."
        Start-Sleep -Seconds 30
    }
}
# ... and its Unity gone altogether: one still closing (its lock already let go) made the next quit at once, with no report.
while (@(Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" | Where-Object { $_.CommandLine -and $_.CommandLine.Contains($Copy) }).Count -gt 0) {
    if ((Get-Date) -gt $until) { throw "A Unity still runs on the copy after $WaitMinutes minutes." }
    Start-Sleep -Seconds 3
}
$skipDirs = @('.git', 'Temp', 'Logs', 'obj', '.vs', '.vscode')
# The player builds and play logs (over 13 GB on one PC, 12-22) are not part of the check: neither copied nor purged there.
$skipDirs += @((Join-Path $root 'Builds'), (Join-Path $Copy 'Builds'))
$skipFiles = @('*.csproj', '*.sln', '*.slnx') + $Leave
if (!(Test-Path -LiteralPath (Join-Path $Copy 'Library'))) {
    Write-Host "Making the copy (first time, with the Library): $Copy"
    robocopy $root $Copy /MIR /XD @skipDirs /XF @skipFiles /R:1 /W:1 /MT:16 /NP /NFL /NDL | Out-Null
} else {
    Write-Host "Bringing the copy up to date: $Copy"
    robocopy $root $Copy /MIR /XD @($skipDirs + 'Library') /XF @skipFiles /R:1 /W:1 /MT:16 /NP /NFL /NDL | Out-Null
}
if ($LASTEXITCODE -ge 8) { throw "robocopy failed ($LASTEXITCODE)" }
# -Over <folder>: files not in the project yet (its layout, Assets/...), laid over the copy only: to check a change while
# somebody plays in the Editor, when no script may change in the project itself.
if ($Over) {
    robocopy $Over $Copy /E /IS /IT /R:1 /W:1 /NP /NFL /NDL | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "robocopy of -Over failed ($LASTEXITCODE)" }
}
# Left out: robocopy does not purge what it excludes, so take an older copy of them out of the copy's Assets.
foreach ($pattern in $Leave) {
    Get-ChildItem -LiteralPath (Join-Path $Copy 'Assets') -Recurse -File -Filter $pattern -ErrorAction SilentlyContinue |
        ForEach-Object { Write-Host "Left out of the copy: $($_.FullName)"; Remove-Item -LiteralPath $_.FullName }
}
# PITFALLS #53: a Library copied from the real project keeps that editor's process files.
foreach ($f in 'ilpp.pid', 'EditorInstance.json', 'ArtifactDB-lock', 'SourceAssetDB-lock') {
    Remove-Item -LiteralPath (Join-Path $Copy "Library/$f") -ErrorAction SilentlyContinue
}
$logs = Join-Path $Copy 'Logs'
New-Item -ItemType Directory -Path $logs -Force | Out-Null
$unityLog = Join-Path $logs 'royalmenagerie_unity.log'
$method = if ($Dump) { 'ChessFight.PawnRush.Editor.RoyalMenagerieBlockoutDump.RunBatch' } elseif ($Play) { 'ChessFight.PawnRush.Editor.RoyalMenageriePlayCheck.RunPlayBatch' } else { 'ChessFight.PawnRush.Editor.RoyalMenagerieValidation.RunBatch' }
$arguments = @('-batchmode', '-projectPath', "`"$Copy`"", '-executeMethod', $method, '-logFile', "`"$unityLog`"")
# 12-21 z-fighting (with -Play): -ZFight scans the faces lying in one plane over each other as drawn (RoyalMenagerieZFight,
# <copy>/Logs/RoyalMenagerieValidation/zfight.txt); -ZFix the same with the pushes off, and writes the pushes, copied here to
# Assets/Resources/RoyalMenagerie/zfix.txt (RoyalMenagerieDressing.ZFix). After a model is exported again, run -ZFix again.
if ($ZFight) { $arguments += '-rmZFight' }
if ($ZFix) { $arguments += '-rmZFix' }
# 12-21 (with -Play): -Outside also shoots the cage from outside all round, low and high (rm_play_out_*.png)
if ($Outside) { $arguments += '-rmOutside' }
# 12-22 (with -Play): -Online runs it on the prefab tests' online clock (F12: today's Unix seconds), play_online.txt
if ($Online) { $arguments += '-rmOnline' }
Write-Host "Running $method in Unity (batch mode)..."
$started = Get-Date
# (not -Wait: that waits for every program Unity started as well, and after a compile error the compiler's server
# stays on for ten minutes, with everyone else's turn)
$unity = Start-Process -FilePath (Join-Path $UnityEditor 'Unity.exe') -ArgumentList $arguments -PassThru
$null = $unity.Handle      # kept, or ExitCode reads empty
$unity.WaitForExit()
if ($Dump) {
    $dumped = Join-Path $Copy 'ArtSource/PawnRush/RoyalMenagerieModels/rm_blockout.json'
    if ((Test-Path -LiteralPath $dumped) -and (Get-Item -LiteralPath $dumped).LastWriteTime -ge $started) {
        Copy-Item -LiteralPath $dumped -Destination (Join-Path $root 'ArtSource/PawnRush/RoyalMenagerieModels/rm_blockout.json') -Force
        Write-Host "Dumped: ArtSource/PawnRush/RoyalMenagerieModels/rm_blockout.json"
    } else { Write-Host 'No dump from this run'; if (Test-Path -LiteralPath $unityLog) { Get-Content -LiteralPath $unityLog -Tail 40 -Encoding UTF8 } }
    Write-Host "Unity exit code $($unity.ExitCode)"
    $turn.ReleaseMutex()
    exit $unity.ExitCode
}
$zfixMade = Join-Path $logs 'RoyalMenagerieValidation/zfix.txt'
if ($ZFix -and (Test-Path -LiteralPath $zfixMade) -and (Get-Item -LiteralPath $zfixMade).LastWriteTime -ge $started) {
    # (with -Over: beside the models it was made for, not into the project yet)
    $zfixTo = Join-Path $(if ($Over) { $Over } else { $root }) 'Assets/Resources/RoyalMenagerie/zfix.txt'
    Copy-Item -LiteralPath $zfixMade -Destination $zfixTo -Force
    Write-Host "zfix.txt copied to $zfixTo"
}
$report = Join-Path $logs ('RoyalMenagerieValidation/' + $(if ($Play -and $Online) { 'play_online.txt' } elseif ($Play) { 'play.txt' } else { 'menagerie.txt' }))
if ((Test-Path -LiteralPath $report) -and (Get-Item -LiteralPath $report).LastWriteTime -ge $started) {
    Get-Content -LiteralPath $report -Encoding UTF8
} else {
    Write-Host "No report from this run at $report; the end of Unity's log:"
    if (Test-Path -LiteralPath $unityLog) { Get-Content -LiteralPath $unityLog -Tail 40 -Encoding UTF8 }
}
if ($Out) {
    New-Item -ItemType Directory -Path $Out -Force | Out-Null
    Get-ChildItem -LiteralPath (Join-Path $logs 'RoyalMenagerieValidation') -File -ErrorAction SilentlyContinue |
        Where-Object { $_.LastWriteTime -ge $started } | Copy-Item -Destination $Out -Force
    Copy-Item -LiteralPath $unityLog -Destination $Out -Force -ErrorAction SilentlyContinue
}
$turn.ReleaseMutex()
Write-Host "Unity exit code $($unity.ExitCode); results in $(Join-Path $logs 'RoyalMenagerieValidation'), Unity's log $unityLog"
exit $unity.ExitCode
