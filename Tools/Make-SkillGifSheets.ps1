param(
    [string]$Frames = 'Logs/FxSheets',
    [string]$Log = 'Logs/fxsheets_unity.log',
    [string]$Out = 'Assets/Resources/PawnRushSkillClips',
    [int]$Width = 224,
    [int]$Height = 126,
    [int]$Cols = 8,
    [int]$MaxFrames = 40,
    [double]$Fps = 10
)
# The skill tree's hover clips as GIF-like frame sheets (2026-11-27; the user: "영상 촬영은 저화질이여도 되고, gif로
# 재생할꺼라 너무 무거우면 안돼. 그리고 니가 빠르게 찍을 수 있는걸로 해야해"). From the frames Film-SkillFx.ps1 filmed (30 a
# second, its log's "[FxSheet] clip <shot> <skill>" lines): each skill's frames taken $Fps a second (fewer for a long
# shot, $MaxFrames at most), shrunk to $Width x $Height and laid $Cols across in one JPEG - <Out>/<skill>.bytes, which
# the window (PawnRushSkillWindow.Clips.cs) decodes and plays cell by cell; <Out>/clips.txt says "# width height
# columns" and then "<skill> <frames> <frames a second>" a line. Krita's ffmpeg does the work; no Unity needed.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
function Full([string]$p) { if ([System.IO.Path]::IsPathRooted($p)) { $p } else { Join-Path $root $p } }
$Frames = Full $Frames; $Log = Full $Log; $Out = Full $Out
New-Item -ItemType Directory -Path $Out -Force | Out-Null
$ffmpeg = 'C:\Program Files\Krita (x64)\bin\ffmpeg.exe'
# (R966: no Krita on this PC any more - any ffmpeg on PATH does the same.)
if (-not (Test-Path $ffmpeg)) { $onPath = Get-Command ffmpeg -ErrorAction SilentlyContinue; if ($onPath) { $ffmpeg = $onPath.Source } }
$inv =[System.Globalization.CultureInfo]::InvariantCulture
# The sheets already made stay listed (a run that films only some skills makes only theirs again).
$listed = [ordered]@{}
$indexPath = Join-Path $Out 'clips.txt'
if (Test-Path $indexPath) {
    foreach ($line in (Get-Content $indexPath)) {
        if ($line -match '^(\w+) \d+ ') { $listed[$Matches[1]] = $line }
    }
}
$done = @{}
$total = 0
foreach ($m in (Select-String -Path $Log -Pattern '\[FxSheet\] clip (\w+) (\w+)')) {
    $shot = $m.Matches[0].Groups[1].Value
    $skill = $m.Matches[0].Groups[2].Value
    if ($done.ContainsKey($skill)) { continue }   # (a skill's first shot)
    $dir = Join-Path $Frames $shot
    $count = @(Get-ChildItem $dir -Filter 'f_*.jpg' -ErrorAction SilentlyContinue).Count
    if ($count -eq 0) { Write-Host "No frames for $shot ($skill)"; continue }
    $seconds = $count / 30.0
    $rate = [Math]::Min($Fps, $MaxFrames / $seconds)
    # One frame fewer than the rate gives, so the sheet never ends on an empty cell.
    $n = [Math]::Max(1, [Math]::Min($MaxFrames, [int][Math]::Floor($seconds * $rate) - 1))
    $rows = [int][Math]::Ceiling($n / $Cols)
    $tmp = Join-Path $Out "$skill.tmp.jpg"
    $filter = 'fps={0},scale={1}:{2}:flags=area,tile={3}x{4}' -f $rate.ToString('0.####', $inv), $Width, $Height, $Cols, $rows
    & $ffmpeg -y -loglevel error -framerate 30 -i (Join-Path $dir 'f_%04d.jpg') -vf $filter -frames:v 1 -q:v 7 $tmp
    if (-not (Test-Path $tmp)) { Write-Host "No sheet for $shot ($skill)"; continue }
    $sheet = Join-Path $Out "$skill.bytes"
    Move-Item -Force $tmp $sheet
    $total += (Get-Item $sheet).Length
    $done[$skill] = $true
    $listed[$skill] = '{0} {1} {2}' -f $skill, $n, ($n / $seconds).ToString('0.###', $inv)
}
$index = @("# $Width $Height $Cols") + @($listed.Values)
# (R966: written without a BOM in Windows PowerShell 5.1 as well - its Set-Content has no utf8NoBOM.)
[System.IO.File]::WriteAllText($indexPath, (($index -join "`r`n") + "`r`n"), (New-Object System.Text.UTF8Encoding($false)))
Write-Host ("Sheets: {0} in {1} ({2:0.0} MB)" -f $done.Count, $Out, ($total / 1MB))
