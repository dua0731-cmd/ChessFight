param(
    [string]$Copy = 'C:\유니티\ChessFight_TestCopy',
    [string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor',
    [switch]$Play,
    [switch]$Dressed,
    [switch]$NoLod,
    [switch]$ZFight,
    [switch]$ZFix
)
# R1064: the knight stables' (나이트 마구간) grey-box checks on a copy of this project, so the Editor can keep the original
# open (the rooks' rampart walk's way). Brings the copy up to date with this folder (never the copy's own Library), then
# runs KnightStablesValidation.RunBatch there in batch mode with a graphics device: Edit mode only - the section checks, what
# is there, which faces can be held, where each climb's top-out lands, floors that come and go, the clock's functions at
# their marked times, and 12 pictures with every device where the shared clock has it. With -Play it runs
# KnightStablesPlayCheck.RunPlayBatch instead: the section in Play for 13.6 s with stand-ins the devices should or should
# not reach. Results: <copy>/Logs/KnightStablesValidation (stables.txt, play.txt, *.png), Unity's log
# <copy>/Logs/knightstables_unity.log. Not a play test with people and not online.
#   ./Tools/Run-KnightStables.ps1
#   ./Tools/Run-KnightStables.ps1 -Play
#   ./Tools/Run-KnightStables.ps1 -Dressed -ZFight   (R1072 12-16: z-fighting as drawn, zfight.txt)
#   ./Tools/Run-KnightStables.ps1 -Dressed -ZFix     (the same without the pushes; writes the pushes and copies them here
#        to Assets/Resources/KnightStables/zfix.txt - again after a stables model is exported)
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
$unityLog = Join-Path $logs 'knightstables_unity.log'
# -Dressed (12-12): the Edit checks and pictures with the models laid over the grey box (dressed_*.png).
$method = if ($Play) { 'ChessFight.PawnRush.Editor.KnightStablesPlayCheck.RunPlayBatch' } elseif ($Dressed -or $ZFight -or $ZFix) { 'ChessFight.PawnRush.Editor.KnightStablesValidation.RunDressedBatch' } else { 'ChessFight.PawnRush.Editor.KnightStablesValidation.RunBatch' }
$arguments = @('-batchmode', '-projectPath', "`"$Copy`"", '-executeMethod', $method, '-logFile', "`"$unityLog`"")
# -NoLod (R1072, 12-13): every model drawn whole, no far views (KnightStablesDressing.Lod.cs), to compare pictures.
if ($NoLod) { $arguments += '-ksNoLod' }
# -ZFight / -ZFix (R1072, 12-16): faces in one plane over each other (KnightStablesValidation.ZFight; with -Dressed).
if ($ZFight) { $arguments += '-ksZFight' }
if ($ZFix) { $arguments += '-ksZFix' }
Write-Host "Running $method in Unity (batch mode)..."
$started = Get-Date
$unity = Start-Process -FilePath (Join-Path $UnityEditor 'Unity.exe') -ArgumentList $arguments -Wait -PassThru
$report = Join-Path $logs ('KnightStablesValidation/' + $(if ($Play) { 'play.txt' } else { 'stables.txt' }))
if ((Test-Path -LiteralPath $report) -and (Get-Item -LiteralPath $report).LastWriteTime -ge $started) {
    Get-Content -LiteralPath $report -Encoding UTF8
} else {
    Write-Host "No report from this run at $report; the end of Unity's log:"
    if (Test-Path -LiteralPath $unityLog) { Get-Content -LiteralPath $unityLog -Tail 40 -Encoding UTF8 }
}
$zfixMade = Join-Path $logs 'KnightStablesValidation/zfix.txt'
if ($ZFix -and (Test-Path -LiteralPath $zfixMade) -and (Get-Item -LiteralPath $zfixMade).LastWriteTime -ge $started) {
    Copy-Item -LiteralPath $zfixMade -Destination (Join-Path $root 'Assets/Resources/KnightStables/zfix.txt') -Force
    Write-Host "zfix.txt copied to Assets/Resources/KnightStables/zfix.txt"
}
Write-Host "Unity exit code $($unity.ExitCode); results in $(Join-Path $logs 'KnightStablesValidation'), Unity's log $unityLog"
exit $unity.ExitCode
