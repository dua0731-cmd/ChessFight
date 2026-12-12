param(
    [string]$Copy = 'C:\유니티\ChessFight_TestCopy',
    [string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor',
    [switch]$Play,
    [switch]$Dump
)
# R1083: with -Dump it runs PortraitGalleryBlockoutDump.RunBatch instead and copies the copy's
# ArtSource/PawnRush/PortraitGalleryModels/pg_blockout.json back here (for pg_blockout.py, the modelling bench).
# R1068: the royal portrait gallery's (왕실 초상화 회랑) grey-box checks on a copy of this project, so the Editor can keep
# the original open (the knight stables' way). Brings the copy up to date with this folder (never the copy's own Library),
# then runs PortraitGalleryValidation.RunBatch there in batch mode with a graphics device: Edit mode only - the section
# checks, what is there, the online bytes' round trip, which faces can be held, where each climb's top-out lands, floors
# that come and go, the clock's functions at their marked times, the rooms' draw over 400 seeds, and 16 pictures with every
# device where the shared clock has it. With -Play it runs PortraitGalleryPlayCheck.RunPlayBatch instead: the section in
# Play for 13.6 s with stand-ins the devices should or should not reach. Results: <copy>/Logs/PortraitGalleryValidation
# (gallery.txt, play.txt, *.png), Unity's log <copy>/Logs/portraitgallery_unity.log. Not a play test with people and not
# online.
#   ./Tools/Run-PortraitGallery.ps1
#   ./Tools/Run-PortraitGallery.ps1 -Play
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$lock = Join-Path $Copy 'Temp/UnityLockfile'
if (Test-Path -LiteralPath $lock) {
    try { [System.IO.File]::Open($lock, 'Open', 'ReadWrite', 'None').Dispose() }
    catch { throw "A Unity is still open on the copy ($lock is locked): close it or end the leftover Unity.exe, then run again." }
}
$skipDirs = @('.git', 'Temp', 'Logs', 'obj', '.vs', '.vscode')
$skipFiles = @('*.csproj', '*.sln', '*.slnx')
if (!(Test-Path -LiteralPath (Join-Path $Copy 'Library'))) {
    Write-Host "Making the copy (first time, with the Library): $Copy"
    robocopy $root $Copy /MIR /XD @skipDirs /XF @skipFiles /R:1 /W:1 /MT:16 /NP /NFL /NDL | Out-Null
} else {
    Write-Host "Bringing the copy up to date: $Copy"
    robocopy $root $Copy /MIR /XD @($skipDirs + 'Library') /XF @skipFiles /R:1 /W:1 /MT:16 /NP /NFL /NDL | Out-Null
}
if ($LASTEXITCODE -ge 8) { throw "robocopy failed ($LASTEXITCODE)" }
# PITFALLS #53: a Library copied from the real project keeps that editor's process files.
foreach ($f in 'ilpp.pid', 'EditorInstance.json', 'ArtifactDB-lock', 'SourceAssetDB-lock') {
    Remove-Item -LiteralPath (Join-Path $Copy "Library/$f") -ErrorAction SilentlyContinue
}
$logs = Join-Path $Copy 'Logs'
New-Item -ItemType Directory -Path $logs -Force | Out-Null
$unityLog = Join-Path $logs 'portraitgallery_unity.log'
if ($Dump) {
    $method = 'ChessFight.PawnRush.Editor.PortraitGalleryBlockoutDump.RunBatch'
    $json = 'ArtSource/PawnRush/PortraitGalleryModels/pg_blockout.json'
    $arguments = @('-batchmode', '-projectPath', "`"$Copy`"", '-executeMethod', $method, '-logFile', "`"$unityLog`"")
    Write-Host "Running $method in Unity (batch mode)..."
    $started = Get-Date
    $unity = Start-Process -FilePath (Join-Path $UnityEditor 'Unity.exe') -ArgumentList $arguments -Wait -PassThru
    $made = Join-Path $Copy $json
    if ((Test-Path -LiteralPath $made) -and (Get-Item -LiteralPath $made).LastWriteTime -ge $started) {
        Copy-Item -LiteralPath $made -Destination (Join-Path $root $json) -Force
        Write-Host "Wrote $json ($([math]::Round((Get-Item -LiteralPath $made).Length / 1MB, 1)) MB)"
    } else {
        Write-Host "No dump from this run; the end of Unity's log:"
        if (Test-Path -LiteralPath $unityLog) { Get-Content -LiteralPath $unityLog -Tail 40 -Encoding UTF8 }
    }
    exit $unity.ExitCode
}
$method = if ($Play) { 'ChessFight.PawnRush.Editor.PortraitGalleryPlayCheck.RunPlayBatch' } else { 'ChessFight.PawnRush.Editor.PortraitGalleryValidation.RunBatch' }
$arguments = @('-batchmode', '-projectPath', "`"$Copy`"", '-executeMethod', $method, '-logFile', "`"$unityLog`"")
Write-Host "Running $method in Unity (batch mode)..."
$started = Get-Date
$unity = Start-Process -FilePath (Join-Path $UnityEditor 'Unity.exe') -ArgumentList $arguments -Wait -PassThru
$report = Join-Path $logs ('PortraitGalleryValidation/' + $(if ($Play) { 'play.txt' } else { 'gallery.txt' }))
if ((Test-Path -LiteralPath $report) -and (Get-Item -LiteralPath $report).LastWriteTime -ge $started) {
    Get-Content -LiteralPath $report -Encoding UTF8
} else {
    Write-Host "No report from this run at $report; the end of Unity's log:"
    if (Test-Path -LiteralPath $unityLog) { Get-Content -LiteralPath $unityLog -Tail 40 -Encoding UTF8 }
}
Write-Host "Unity exit code $($unity.ExitCode); results in $(Join-Path $logs 'PortraitGalleryValidation'), Unity's log $unityLog"
exit $unity.ExitCode
