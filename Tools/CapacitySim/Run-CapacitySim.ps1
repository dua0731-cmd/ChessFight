# Runs a list of runs, a few at a time, and prints one table line for each. A list has one run a line:
#   <name> key=value key=value ...        (the keys are in CrowdSim.cs, Parse; '#' starts a remark)
#   powershell -File Tools/CapacitySim/Run-CapacitySim.ps1 -List Tools/CapacitySim/runs/ladder.txt -Out ladder
# -Improved builds and uses the session with improve.patch (its switches are off unless a line turns them on).
# Results: Temp/CapacitySim/out/<Out>/NNNN.jsonl (numbers), .txt (the report of a run), _series.csv (second by second).
param([Parameter(Mandatory)][string]$List, [Parameter(Mandatory)][string]$Out, [int]$AtOnce = 3, [switch]$Improved, [double]$NeedGB = 1.3,
      [string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor')
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8
$repo = (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent) -replace '\\', '/'
$dll = & "$PSScriptRoot/Build-CapacitySim.ps1" -Improved:$Improved -UnityEditor $UnityEditor | Select-Object -Last 1
$dotnet = "$UnityEditor/Data/NetCoreRuntime/dotnet.exe"
$dir = "$repo/Temp/CapacitySim/out/$Out"; New-Item -ItemType Directory -Force -Path $dir | Out-Null
$runs = @([IO.File]::ReadAllLines((Resolve-Path $List).Path, [Text.Encoding]::UTF8) | ForEach-Object { $_.Trim() } | Where-Object { $_ -and -not $_.StartsWith('#') })
function Get-FreeGB { (Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory / 1MB }
$live = @(); $next = 0
while ($next -lt $runs.Count -or $live.Count)
{
    $live = @($live | Where-Object { -not $_.HasExited })
    # Never one more beside others while little memory is left: a run of 100,000 players or more takes 1 to 2 GB.
    if ($next -lt $runs.Count -and $live.Count -lt $AtOnce -and ($live.Count -eq 0 -or (Get-FreeGB) -gt $NeedGB))
    {
        $file = '{0}/{1:0000}.jsonl' -f $dir, $next
        if (Test-Path $file) { Remove-Item $file }
        $p = Start-Process -FilePath $dotnet -ArgumentList "`"$dll`" $($runs[$next]) `"out=$file`"" -PassThru -WindowStyle Hidden
        try { $p.PriorityClass = 'BelowNormal' } catch { }
        $live += $p; $next++; Start-Sleep -Milliseconds 700
    }
    else { Start-Sleep -Seconds 1 }
}
'판 | 누름/초 | 경기로 나감/초 | 줄 기울기(명/초) | 폰 50/90% | 소드 50/90% | 전체 50/90% | 60초 넘음% | 거절% | 10초 최다 입장 99%/최대 | 위반 | 매칭 멈춤'
$cell = { param($x, $d) if ($null -eq $x -or $x -lt 0) { '-' } else { $x.ToString("F$d", [Globalization.CultureInfo]::InvariantCulture) } }
foreach ($f in Get-ChildItem $dir -Filter '*.jsonl' | Sort-Object Name | Select-Object -First $runs.Count)
{
    $r = [IO.File]::ReadAllLines($f.FullName, [Text.Encoding]::UTF8)[-1] | ConvertFrom-Json
    '{0} | {1} | {2} | {3} | {4}/{5} | {6}/{7} | {8}/{9} | {10} | {11} | {12}/{13} | {14} | {15}' -f $r.name, (& $cell $r.arrive 1), (& $cell $r.served 1), $r.slope,
        (& $cell $r.pr50 0), (& $cell $r.pr90 0), (& $cell $r.sf50 0), (& $cell $r.sf90 0), (& $cell $r.all50 0), (& $cell $r.all90 0), (& $cell $r.over60 1), (& $cell $r.refusedPct 1),
        (& $cell $r.joins10p99 0), (& $cell $r.joins10max 0), $r.violationCount, $r.stopCount
}
