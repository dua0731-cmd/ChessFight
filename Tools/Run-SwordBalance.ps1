param(
    [string]$Name = 'now',
    [string]$Tune = '',
    [int]$Matches = 4,
    [int]$Procs = 8,
    [int]$Seed = 1000,
    [switch]$Build,
    [string]$Copy = 'C:\유니티\ChessFight_TestCopy',
    [string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor',
    [string]$Python = 'C:/Program Files/Blender Foundation/Blender 5.2/5.2/python/bin/python.exe',
    [int]$WaitMinutes = 60
)
# 2027-01-01 (R1229; the user: "스킬 밸런스를 맞춰봐 너무 한 기물만 높아서는 안되고 한 기물만 낮아서는 안돼"): Sword Fight bot matches, 4 v 4,
# counted by piece and by means - who felled whom with the sword, F, E, the third skill or the ultimate, each skill's uses,
# hits and falls a use. The game's own code (SwordBotRunner), in a small player with one empty scene and no drawing.
# Bots, not people: a direction, never a confirmation.
#   ./Tools/Run-SwordBalance.ps1 -Build                     build the player from this folder (about 4 minutes), then 32 matches
#   ./Tools/Run-SwordBalance.ps1 -Name a -Tune tune.txt     the same player with numbers of its own (no build)
# -Tune: a line a number, "skills.bishopPush = 3.5" (SwordFightSkillParams), "edge.knightCooldown = 18" (SwordFightEdgeParams),
#   "third.knightPush = 3" (SwordFightThirdParams), "cool.Bishop = 16" (SwordThird.Cooldown), "x.eager = 1" (bots that use a
#   skill as soon as it is ready: the game's own wait long, and a cooldown's weight shows only with these). "#" starts a note.
# -Procs: matches run side by side (8 take about 2.6 GB and most of this PC at low priority; a round of them 3.5 minutes).
# Results: <copy>/Logs/SwordBalance/<Name> (s*.jsonl a line a match, p*.log each player's log); the table is printed, and
# again with: python Tools/SwordBalance/table.py <copy>/Logs/SwordBalance/<Name> [more folders, counted together]. A few dozen
# matches still swing; steady.py pools every run (hits are many, falls few), multi.py counts how many one use fells.
# The player and its copied files never go into this folder: the copy alone is changed (Tools/SwordBalance/overlay.ps1).
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$exe = Join-Path $Copy 'Builds/SwordBench/SwordBench.exe'
$logs = Join-Path $Copy 'Logs'
if ($Build -or !(Test-Path -LiteralPath $exe)) {
    # One check at a time on the copy (its name is every newer Run-*.ps1's).
    $turn = New-Object System.Threading.Mutex($false, ('ChessFightCheck_' + ($Copy.ToLowerInvariant() -replace '[^0-9a-z]', '_')))
    try { $mine = $turn.WaitOne([TimeSpan]::FromMinutes($WaitMinutes)) } catch [System.Threading.AbandonedMutexException] { $mine = $true }
    if (!$mine) { throw "Another check still has the copy after $WaitMinutes minutes." }
    try {
        $lock = Join-Path $Copy 'Temp/UnityLockfile'
        if (Test-Path -LiteralPath $lock) {
            try { [System.IO.File]::Open($lock, 'Open', 'ReadWrite', 'None').Dispose() }
            catch { throw "A Unity is still open on the copy ($lock is locked): close it or end the leftover Unity.exe, then run again." }
        }
        $skipDirs = @('.git', 'Temp', 'Logs', 'Builds', 'obj', '.vs', '.vscode')
        $skipFiles = @('*.csproj', '*.sln', '*.slnx')
        $library = if (Test-Path -LiteralPath (Join-Path $Copy 'Library')) { @('Library') } else { @() }
        Write-Host "Bringing the copy up to date: $Copy"
        robocopy $root $Copy /MIR /XD @($skipDirs + $library) /XF @skipFiles /R:1 /W:1 /MT:16 /NP /NFL /NDL | Out-Null
        if ($LASTEXITCODE -ge 8) { throw "robocopy failed ($LASTEXITCODE)" }
        foreach ($f in 'ilpp.pid', 'EditorInstance.json', 'ArtifactDB-lock', 'SourceAssetDB-lock') {
            Remove-Item -LiteralPath (Join-Path $Copy "Library/$f") -ErrorAction SilentlyContinue
        }
        & (Join-Path $PSScriptRoot 'SwordBalance/overlay.ps1') $Copy
        New-Item -ItemType Directory -Path $logs -Force | Out-Null
        $unityLog = Join-Path $logs 'swordbalance_build.log'
        Write-Host 'Building the bench player in Unity (batch mode)...'
        $unity = Start-Process -FilePath (Join-Path $UnityEditor 'Unity.exe') -PassThru -ArgumentList @('-batchmode', '-nographics', '-projectPath', "`"$Copy`"",
            '-executeMethod', 'ChessFight.RagdollLab.Editor.SwordBenchBuild.Build', '-logFile', "`"$unityLog`"")
        $null = $unity.Handle
        $unity.WaitForExit()
        if ($unity.ExitCode) { throw "The build failed ($($unity.ExitCode)): $unityLog" }
    } finally { $turn.ReleaseMutex() }
}
$out = Join-Path $logs "SwordBalance/$Name"
if (Test-Path -LiteralPath $out) { throw "$out is there already: another -Name." }
New-Item -ItemType Directory -Path $out -Force | Out-Null
if ($Tune) { $Tune = (Resolve-Path -LiteralPath $Tune).Path; Copy-Item -LiteralPath $Tune (Join-Path $out 'tune.txt') }
$started = Get-Date
$players = @()
for ($i = 0; $i -lt $Procs; $i++) {
    $a = "-batchmode -nographics -logFile `"$out\p$i.log`" -botMatch sword -botMatches $Matches -botSeed $($Seed + $i * 100) -botTeamSize 4 -botFrame 60 -botOut `"$out\b$i`" -shareOut `"$out\s$i.jsonl`" -noPlayRecord -noPlayLog"
    if ($Tune) { $a += " -tune `"$Tune`"" }
    $p = Start-Process -FilePath $exe -ArgumentList $a -PassThru
    $null = $p.Handle
    try { $p.PriorityClass = 'BelowNormal' } catch { }
    $players += $p
}
foreach ($p in $players) { $p.WaitForExit() }
Write-Host "$Name : $([int]((Get-Date) - $started).TotalMinutes) min"
& $Python -X utf8 (Join-Path $PSScriptRoot 'SwordBalance/table.py') $out
