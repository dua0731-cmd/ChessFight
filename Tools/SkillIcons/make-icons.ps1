# Draws the skill pictures again: headless Edge shoots skill-icons.html on a clear background at twice its size, once a team
# and once more without the frame for the codex, and slice_icons.py cuts the sheets into
# Assets/Resources/PawnRushSkillIcons (see the page's head).
# -Sword: Sword Fight's own ten instead (sword-icons.html, both teams, into Assets/Resources/SwordFightSkillIcons).
# -Python: a python to use when the PC's own is missing or only the Store's stub (else Blender's is looked for).
param([switch]$Sword, [string]$Python = '')
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
if (-not $Python) {
    $found = Get-Command python -ErrorAction SilentlyContinue
    if ($found -and $found.Source -notlike '*\WindowsApps\*') { $Python = $found.Source }
    else { $Python = Get-ChildItem "$env:ProgramFiles\Blender Foundation\*\*\python\bin\python.exe" -ErrorAction SilentlyContinue | Select-Object -Last 1 -ExpandProperty FullName }
}
if (-not $Python) { throw 'No python found: give one with -Python.' }
$edge = Join-Path ${env:ProgramFiles(x86)} 'Microsoft\Edge\Application\msedge.exe'
$file = if ($Sword) { 'sword-icons.html' } else { 'skill-icons.html' }
$count = ([regex]::Matches((Get-Content (Join-Path $here $file) -Raw), "(?m)^\s*(?:def|alias)\('")).Count
$height = [math]::Ceiling($count / 10) * 128
$page = 'file:///' + ($here -replace '\\', '/') + '/' + $file
$sheets = [ordered]@{ white = ''; black = '?team=b'; art_white = '?art'; art_black = '?art&team=b' }
if ($Sword) { $sheets = [ordered]@{ sword_white = ''; sword_black = '?team=b' } }
# Edge needs its own profile folder for each, or it writes no file.
$runs = foreach ($name in $sheets.Keys) {
    $sheet = Join-Path $env:TEMP "pawnrush-skill-icons-$name.png"
    if (Test-Path $sheet) { Remove-Item $sheet }
    Start-Process $edge -PassThru -WindowStyle Hidden -ArgumentList '--headless=new', '--disable-gpu', '--hide-scrollbars', '--no-first-run',
        "--user-data-dir=$(Join-Path $env:TEMP "pawnrush-skill-icons-edge-$name")", '--force-device-scale-factor=2', '--default-background-color=00000000',
        '--allow-file-access-from-files', "--window-size=1280,$height", "--screenshot=$sheet", ($page + $sheets[$name])
}
$runs | Wait-Process -Timeout 60
# (Plain Python reads and writes the PNGs: a minute a sheet, so all four at once.)
$cuts = foreach ($name in $sheets.Keys) {
    $sheet = Join-Path $env:TEMP "pawnrush-skill-icons-$name.png"
    if (-not (Test-Path $sheet)) { throw "Edge wrote no sheet ($sheet)" }
    $cut = Start-Process $Python -PassThru -NoNewWindow -ArgumentList '-I', "`"$(Join-Path $here 'slice_icons.py')`"", "`"$sheet`"", $name
    $null = $cut.Handle   # kept, or ExitCode reads empty
    $cut
}
$cuts | Wait-Process
if ($cuts | Where-Object { $_.ExitCode -ne 0 }) { throw 'slice_icons.py failed' }
