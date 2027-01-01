# Runs a list of match settings, the same seeds for every line, and prints the means with their 95 % intervals.
#   powershell -ExecutionPolicy Bypass -File Tools/NetSimStudy/Run-NetSim.ps1 -List Tools/NetSimStudy/runs/stages.txt
# A name may be group/variant: the last column is then this line less the first line of its group, seed by seed.
# Results: Temp/NetSimStudy/out/<list>.csv (one row a client; the columns are in Program.cs, Head).
param([Parameter(Mandatory)][string]$List, [int]$Seeds = 16, [int]$AtOnce = 4, [string]$Name = 'game', [string]$Out = '',
      [string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor')
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8
$repo = (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent) -replace '\\', '/'
$dll = & "$PSScriptRoot/Build-NetSim.ps1" -Name $Name -UnityEditor $UnityEditor | Select-Object -Last 1
$file = (Resolve-Path $List).Path
if (-not $Out) { $Out = [IO.Path]::GetFileNameWithoutExtension($file) }
$dir = "$repo/Temp/NetSimStudy/out"; New-Item -ItemType Directory -Force -Path $dir | Out-Null
$live = @()
for ($k = 0; $k -lt $AtOnce; $k++)
{
    Remove-Item "$dir/$Out.$k.part*" -ErrorAction SilentlyContinue
    $p = Start-Process -FilePath "$UnityEditor/Data/NetCoreRuntime/dotnet.exe" -PassThru -WindowStyle Hidden -RedirectStandardError "$dir/$Out.$k.err" `
        -ArgumentList "`"$dll`" run `"$file`" $Seeds `"$dir/$Out.$k.part`" `"$PSScriptRoot/lines.txt`" $k/$AtOnce"
    [void]$p.Handle; try { $p.PriorityClass = 'BelowNormal' } catch { }
    $live += $p
}
$live | ForEach-Object { $_.WaitForExit() }
for ($k = 0; $k -lt $AtOnce; $k++) { if ($live[$k].ExitCode -ne 0) { throw ("Part $k stopped: " + (Get-Content "$dir/$Out.$k.err" -Raw)) } }
$rows = New-Object Collections.Generic.List[string]
for ($k = 0; $k -lt $AtOnce; $k++) { $rows.AddRange([string[]][IO.File]::ReadAllLines("$dir/$Out.$k.part")) }
[IO.File]::WriteAllLines("$dir/$Out.csv", $rows)
Remove-Item "$dir/$Out.*.part*", "$dir/$Out.*.err"

$head = $rows[0].Split(','); $inv = [Globalization.CultureInfo]::InvariantCulture
$show = 'ptAnswered', 'seen50', 'seen95', 'delayMean', 'stops50', 'jumps', 'upKb'; $at = $show | ForEach-Object { [array]::IndexOf($head, $_) }
$t95 = 0, 0, 12.71, 4.303, 3.182, 2.776, 2.571, 2.447, 2.365, 2.306, 2.262, 2.228, 2.201, 2.179, 2.160, 2.145, 2.131, 2.120, 2.110, 2.101, 2.093
# A match is one sample: its clients are averaged first.
$sum = [ordered]@{}
foreach ($r in $rows | Select-Object -Skip 1)
{
    $c = $r.Split(','); $n = $c[0]; $s = $c[1]
    if (-not $sum.Contains($n)) { $sum[$n] = @{} }
    if (-not $sum[$n].ContainsKey($s)) { $sum[$n][$s] = @{ Sum = (New-Object double[] $show.Count); N = (New-Object int[] $show.Count) } }
    for ($i = 0; $i -lt $show.Count; $i++) { if ($c[$at[$i]]) { $sum[$n][$s].Sum[$i] += [double]::Parse($c[$at[$i]], $inv); $sum[$n][$s].N[$i]++ } }
}
function Get-Seeds($g, $i) { $o = @{}; foreach ($s in $g.Keys) { if ($g[$s].N[$i]) { $o[$s] = $g[$s].Sum[$i] / $g[$s].N[$i] } }; $o }
function Format-Mean($v)
{
    $v = @($v); $n = $v.Count; if ($n -eq 0) { return '-' }
    $m = ($v | Measure-Object -Average).Average; if ($n -lt 2) { return $m.ToString('0.0', $inv) }
    $sq = 0.0; foreach ($x in $v) { $sq += ($x - $m) * ($x - $m) }
    $t = if ($n -lt $t95.Count) { $t95[$n] } else { 1.98 }; $w = $t * [Math]::Sqrt($sq / ($n - 1) / $n)
    $f = if ([Math]::Abs($m) -lt 10 -and $w -lt 1) { '0.00' } else { '0.0' }
    $m.ToString($f, $inv) + ' ±' + $w.ToString($f, $inv)
}
'조건 | 반응 평균 | 보임 가운데 | 보임 95 % | 재생 지연 | 50 ms 멈칫/분 | 순간이동/분 | 올림 KB/s | 보임의 차(묶음의 첫 줄과)'
$first = @{}
foreach ($n in $sum.Keys)
{
    $cells = for ($i = 0; $i -lt $show.Count; $i++) { Format-Mean (Get-Seeds $sum[$n] $i).Values }
    $seen = Get-Seeds $sum[$n] 1; $group = $n.Split('/')[0]; $less = ''
    if (-not $first.ContainsKey($group)) { $first[$group] = $seen }
    else { $base = $first[$group]; $less = Format-Mean @(foreach ($s in $seen.Keys) { if ($base.ContainsKey($s)) { $seen[$s] - $base[$s] } }) }
    (@($n) + $cells + $less) -join ' | '
}
