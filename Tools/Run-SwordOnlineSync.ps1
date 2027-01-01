# 2027-01-01 (R1229): Sword Fight as the PC that runs the physics has it and as a joining PC draws it, set side by side.
# The match scene is played in the test copy's Unity with the match's own link: first as the host of eight seats (seven of them
# by real input packets over a simulated line), every byte it sends taken down; then as a joining PC fed those bytes and nothing
# else (Tools/SwordOnlineSync/SwordOnlineSync.cs.txt, laid over the copy only). compare.py says where they part.
#   ./Tools/Run-SwordOnlineSync.ps1 [-Rounds skills,old,ults] [-Only queen_dark,ult_king] [-Viewer 2] [-Line 90/15/2] [-NoShots]
# -Line: round trip ms / jitter ms / loss %. Results: <Out> (report.txt, pictures host | joining PC). No Steam, no second PC.
param(
    [string]$Copy = 'C:\유니티\ChessFight_TestCopy',
    [string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor',
    [string]$Rounds = 'skills,old,ults',
    [string]$Only = '',
    [int]$Viewer = 2,
    [string]$Line = '90/15/2',
    [string]$Over = '',
    [string]$Out = 'Logs/SwordOnlineSync',
    [switch]$NoShots,
    [switch]$NoSync,
    [int]$WaitMinutes = 60
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
if (![IO.Path]::IsPathRooted($Out)) { $Out = Join-Path $root $Out }
$turn = New-Object System.Threading.Mutex($false, ('ChessFightCheck_' + ($Copy.ToLowerInvariant() -replace '[^0-9a-z]', '_')))
try { $mine = $turn.WaitOne([TimeSpan]::FromMinutes($WaitMinutes)) } catch [System.Threading.AbandonedMutexException] { $mine = $true }
if (!$mine) { throw "Another check still has the copy after $WaitMinutes minutes." }
$laid = @()
$code = 1
try {
    $lock = Join-Path $Copy 'Temp/UnityLockfile'
    if (Test-Path -LiteralPath $lock) {
        try { [System.IO.File]::Open($lock, 'Open', 'ReadWrite', 'None').Dispose() }
        catch { throw "A Unity is still open on the copy ($lock is locked)." }
    }
    if (!$NoSync) {
        $skipDirs = @('.git', 'Temp', 'Logs', 'Builds', 'obj', '.vs', '.vscode')
        if (Test-Path -LiteralPath (Join-Path $Copy 'Library')) { $skipDirs += 'Library' }
        Write-Host "Bringing the copy up to date: $Copy"
        robocopy $root $Copy /MIR /XD @skipDirs /XF '*.csproj' '*.sln' '*.slnx' /R:1 /W:1 /MT:16 /NP /NFL /NDL | Out-Null
        if ($LASTEXITCODE -ge 8) { throw "robocopy failed ($LASTEXITCODE)" }
    }
    # PITFALLS #53: the open editor's process files are never the copy's.
    foreach ($f in 'ilpp.pid', 'EditorInstance.json', 'ArtifactDB-lock', 'SourceAssetDB-lock') { Remove-Item -LiteralPath (Join-Path $Copy "Library/$f") -ErrorAction SilentlyContinue }
    if ($Over) { Copy-Item -Path (Join-Path $Over 'Assets') -Destination $Copy -Recurse -Force }
    $from = Join-Path $PSScriptRoot 'SwordOnlineSync'
    $laid = @((Join-Path $Copy 'Assets/Scripts/RagdollLab/SwordFightSkills/SwordOnlineSync.cs'), (Join-Path $Copy 'Assets/Scripts/RagdollLabEditor/SwordOnlineSyncRun.cs'))
    Copy-Item (Join-Path $from 'SwordOnlineSync.cs.txt') $laid[0] -Force
    Copy-Item (Join-Path $from 'SwordOnlineSyncRun.cs.txt') $laid[1] -Force
    $logs = Join-Path $Copy 'Logs'
    New-Item -ItemType Directory -Path $logs, $Out -Force | Out-Null
    $unityLog = Join-Path $logs 'swordonlinesync_unity.log'
    $arguments = @('-batchmode', '-projectPath', "`"$Copy`"", '-executeMethod', 'ChessFight.RagdollLab.Editor.SwordOnlineSyncRun.RunPlayBatch', '-logFile', "`"$unityLog`"",
                   '-syncrounds', $Rounds, '-syncviewer', $Viewer, '-syncline', $Line, '-syncshots', $(if ($NoShots) { '0' } else { '1' }))
    if ($Only) { $arguments += @('-synconly', $Only) }
    Write-Host 'Playing the match twice in Unity (batch mode)...'
    $started = Get-Date
    $unity = Start-Process -FilePath (Join-Path $UnityEditor 'Unity.exe') -ArgumentList $arguments -PassThru
    $null = $unity.Handle
    $unity.WaitForExit()
    $code = $unity.ExitCode
    $made = Join-Path $logs 'SwordOnlineSync'
    $rows = Join-Path $made 'rows.csv'
    Copy-Item -LiteralPath $unityLog -Destination $Out -Force -ErrorAction SilentlyContinue
    if (!(Test-Path -LiteralPath $rows) -or (Get-Item -LiteralPath $rows).LastWriteTime -lt $started) {
        Write-Host "Nothing came of it (exit code $code). Unity's log:"
        Select-String -Path $unityLog -Pattern 'error CS|SwordOnlineSync|Exception' -Encoding UTF8 | Select-Object -First 40 | ForEach-Object { $_.Line }
        if ($code -eq 0) { $code = 3 }
    } else {
        Get-ChildItem -LiteralPath $Out -File | Where-Object { $_.Extension -in '.jpg', '.csv' -or $_.Name -in 'report.txt', 'notes.txt' } | Remove-Item -Force
        Copy-Item -Path (Join-Path $made '*') -Destination $Out -Force
    }
} finally {
    foreach ($f in $laid) { Remove-Item -LiteralPath $f, "$f.meta" -Force -ErrorAction SilentlyContinue }
    $turn.ReleaseMutex()
}
if ($code -eq 0) {
    $python = Get-ChildItem 'C:/Program Files/Blender Foundation/*/*/python/bin/python.exe' -ErrorAction SilentlyContinue | Select-Object -Last 1
    if ($python) { & $python.FullName (Join-Path $PSScriptRoot 'SwordOnlineSync/compare.py') $Out; $code = $LASTEXITCODE }
    else { Write-Host "No Blender python for compare.py; the rows are in $Out" }
}
exit $code
