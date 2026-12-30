param(
    [string]$Copy = 'C:\유니티\ChessFight_TestCopy',
    [string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor',
    [switch]$Sand,
    [switch]$Elephant,
    [switch]$Croc,
    [switch]$Rest,
    [switch]$Light,
    [switch]$Sounds,
    [string]$Looks = '',
    [string]$Views = '',
    [switch]$LooksOnly,
    [switch]$OnlineClock,
    [string[]]$Leave = @(),
    [string]$Over = '',
    [int]$WaitMinutes = 60,
    [string]$Out = ''
)
# R1121 12-27: the royal menagerie's effects (RoyalMenagerieFxCheck.RunBatch) in Play on a copy of this project, so the Editor
# can keep the original open, with real pawns: the crabs' beach of grains (prints, what is thrown up, what it costs), the
# elephants' and the crocodiles' warnings beside the flat rings they replace (the same instant drawn both ways), the kangaroos'
# dust, the giraffes' leaves, the orangutans' hands. -Sand / -Elephant / -Croc / -Rest: only those. -OnlineClock: with the
# obstacle clock as large as online (1.8 billion s). -Out <folder>: the report and the pictures copied there. Results:
# <copy>/Logs/RoyalMenagerieFx. Not a play test with people and not online.
# -Light: only the zoo's own light (RoyalMenagerieLightCheck.cs), every view without and with it; -Looks <file>: other numbers
# tried, a line each (a name, then field=value ...); -Views '01,04' (quoted): only those views; -LooksOnly: stop after
# the pictures (choosing numbers: no costs, no coming and going).
# -Sounds: only the sounds (RoyalMenagerieSoundCheck.cs): every clip there, the floors marked, each sound heard and when.
#   ./Tools/Run-RoyalMenagerieFx.ps1 -Sand -Out C:/somewhere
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
$unityLog = Join-Path $logs 'royalmenagerie_fx_unity.log'
$arguments = @('-batchmode', '-projectPath', "`"$Copy`"", '-executeMethod', 'ChessFight.PawnRush.Editor.RoyalMenagerieFxCheck.RunBatch', '-logFile', "`"$unityLog`"")
if ($Sand -or $Elephant -or $Croc -or $Rest) { $arguments += '-rfOnly' }
if ($Sand) { $arguments += '-rfSand' }
if ($Elephant) { $arguments += '-rfElephant' }
if ($Croc) { $arguments += '-rfCroc' }
if ($Rest) { $arguments += '-rfRest' }
if ($OnlineClock) { $arguments += '-rfOnlineClock' }
if ($Light) { $arguments += '-rfLight' }
if ($Sounds) { $arguments += '-rfSounds' }
if ($Looks) { $arguments += @('-rfLooks', "`"$Looks`"") }
if ($Views) { $arguments += @('-rfViews', $Views) }
if ($LooksOnly) { $arguments += '-rfLooksOnly' }
$started = Get-Date
# (not -Wait: that waits for every program Unity started as well)
$unity = Start-Process -FilePath (Join-Path $UnityEditor 'Unity.exe') -ArgumentList $arguments -PassThru
$null = $unity.Handle      # kept, or ExitCode reads empty
$unity.WaitForExit()
$results = Join-Path $logs 'RoyalMenagerieFx'
$report = Join-Path $results 'effects.txt'
if ((Test-Path -LiteralPath $report) -and (Get-Item -LiteralPath $report).LastWriteTime -ge $started) {
    Get-Content -LiteralPath $report -Encoding UTF8
} else {
    Write-Host 'No report from this run; the compile errors and the end of Unity''s log:'
    if (Test-Path -LiteralPath $unityLog) {
        Get-Content -LiteralPath $unityLog -Encoding UTF8 | Select-String 'error CS' | Select-Object -First 20 -Unique
        Get-Content -LiteralPath $unityLog -Tail 15 -Encoding UTF8
    }
}
if ($Out) {
    New-Item -ItemType Directory -Path $Out -Force | Out-Null
    Get-ChildItem -LiteralPath $results -File -ErrorAction SilentlyContinue | Where-Object { $_.LastWriteTime -ge $started } | Copy-Item -Destination $Out -Force
    Copy-Item -LiteralPath $unityLog -Destination $Out -Force -ErrorAction SilentlyContinue
}
$turn.ReleaseMutex()
Write-Host ("Unity exit code $($unity.ExitCode), " + [int]((Get-Date) - $started).TotalSeconds + " s")
exit $unity.ExitCode
