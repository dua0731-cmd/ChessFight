param(
    [string]$Copy = 'C:\유니티\ChessFight_TestCopy',
    [string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor',
    [string]$Section = 'workshop',
    [string]$Only = '',
    [int]$Seconds = 0,
    [switch]$NoTakeover,
    [switch]$Far,
    [switch]$RunOn,
    [string]$Leave = '',
    [switch]$Trace,
    [string]$Over = '',
    [int]$WaitMinutes = 60,
    [string]$Out = ''
)
# 12-26 (R1121, R1123): a whole Pawn Rush section played as the host with real pawns at its devices, then drawn from its own
# snapshots as a client that has just loaded it, and compared (SectionOnlineCheck.RunBatch); last the host leaves half way.
# -Section workshop (2-8) / menagerie (1-7) / any `static Plan <Section>()` of SectionOnlineCheck.<section>.cs; several: 'stables,yard'
# (one Unity for all of them). What is heard on each side is compared as well (SectionOnlineCheck.Sounds.cs). -Only <part of a pawn's name>: that pawn alone. -Seconds: how long the host plays.
# -Far (12-27): over a far line instead of a good one - 30 snapshots a second, late, lost, and nothing for half a second every 8 s;
# the host leaves without a word (SectionOnlineCheck.Far.cs). -RunOn (12-28, R1228): -Far with the client's picture going on
# past its newest snapshot when the next is late, as the game's does (RunOnPicture, stage 1). -NoTakeover: without the host leaving; -Leave '14.3 23': when it leaves (s). -Trace: the pawns' parts right after. -Out <folder>: the report copied there. Results: <copy>/Logs/SectionOnline.
# One process on one PC: not Steam, not two PCs, not a play test with people.
#   ./Tools/Run-SectionOnline.ps1 -Section menagerie -Out C:/somewhere
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
# 12-26 (R1194): a worktree may hold its models and sounds as Git LFS pointers (132 bytes of text): the check then plays a map
# without them, and hears nothing. Fill them in first (git lfs checkout).
$pointers = @(Get-ChildItem -LiteralPath (Join-Path $root 'Assets') -Recurse -File | Where-Object { $_.Length -lt 200 -and $_.Extension -match '^\.(fbx|glb|png|jpg|tga|exr|wav|ogg|mp3)$' } |
    Where-Object { [System.IO.File]::ReadAllText($_.FullName).StartsWith('version https://git-lfs') })
if ($pointers.Count -gt 0) { throw "$($pointers.Count) files under Assets are Git LFS pointers, not the files themselves ($($pointers[0].Name), ...): run 'git lfs checkout' here first." }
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
$skipFiles = @('*.csproj', '*.sln', '*.slnx')
if (!(Test-Path -LiteralPath (Join-Path $Copy 'Library'))) {
    Write-Host "Making the copy (first time, with the Library): $Copy"
    robocopy $root $Copy /MIR /XD @skipDirs /XF @skipFiles /R:1 /W:1 /MT:16 /NP /NFL /NDL | Out-Null
} else {
    Write-Host "Bringing the copy up to date: $Copy"
    robocopy $root $Copy /MIR /XD @($skipDirs + 'Library') /XF @skipFiles /R:1 /W:1 /MT:16 /NP /NFL /NDL | Out-Null
}
if ($LASTEXITCODE -ge 8) { throw "robocopy failed ($LASTEXITCODE)" }
# -Over <folder> (12-28, as Run-RoyalMenagerieFx.ps1's): files not in the project yet (its layout, Assets/...), laid over the copy only.
if ($Over) {
    robocopy $Over $Copy /E /IS /IT /R:1 /W:1 /NP /NFL /NDL | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "robocopy of -Over failed ($LASTEXITCODE)" }
}
# PITFALLS #53: a Library copied from the real project keeps that editor's process files.
foreach ($f in 'ilpp.pid', 'EditorInstance.json', 'ArtifactDB-lock', 'SourceAssetDB-lock') {
    Remove-Item -LiteralPath (Join-Path $Copy "Library/$f") -ErrorAction SilentlyContinue
}
$logs = Join-Path $Copy 'Logs'
New-Item -ItemType Directory -Path $logs -Force | Out-Null
$unityLog = Join-Path $logs 'section_online_unity.log'
$arguments = @('-batchmode', '-projectPath', "`"$Copy`"", '-executeMethod', 'ChessFight.PawnRush.Editor.SectionOnlineCheck.RunBatch', '-logFile', "`"$unityLog`"", '-onlineSection', "`"$Section`"")
if ($Only) { $arguments += @('-onlineOnly', "`"$Only`"") }
if ($Seconds -gt 0) { $arguments += @('-onlineSeconds', "$Seconds") }
if ($Leave) { $arguments += @('-onlineLeave', "`"$Leave`"") }
if ($Trace) { $arguments += '-onlineTrace' }
if ($NoTakeover) { $arguments += '-onlineNoTakeover' }
if ($Far -or $RunOn) { $arguments += '-onlineFar' }
if ($RunOn) { $arguments += '-onlineRunOn' }
$started = Get-Date
# (not -Wait: that waits for every program Unity started as well)
$unity = Start-Process -FilePath (Join-Path $UnityEditor 'Unity.exe') -ArgumentList $arguments -PassThru
$null = $unity.Handle      # kept, or ExitCode reads empty
$unity.WaitForExit()
$results = Join-Path $logs 'SectionOnline'
$report = Join-Path $results 'online.txt'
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
