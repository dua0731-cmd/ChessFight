# Runs scenarios of the matchmaking load simulation (R1035) a few at a time. Each entry of -Runs is one run's arguments
# ("name key=value ..."); every run writes its own part file next to -Out, and the parts are joined into -Out at the end.
#   ./Run-MatchLoadSim.ps1 -Out C:/somewhere/small.jsonl -Parallel 6 -Runs 'n12 players=12 over=20 for=600 seed=1', ...
#   & $mono Temp/MatchLoadSim/LoadSim.exe table C:/somewhere/small.jsonl      (the runs as a Markdown table)
param(
    [Parameter(Mandatory = $true)][string]$Out,
    [Parameter(Mandatory = $true)][string[]]$Runs,
    [int]$Parallel = 4,
    [string]$Exe = '',
    [string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor')
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$mono = Join-Path $UnityEditor 'Data/MonoBleedingEdge/bin/mono.exe'
if (-not $Exe) { $Exe = Join-Path $projectRoot 'Temp/MatchLoadSim/LoadSim.exe' }
$directory = Join-Path (Split-Path $Out -Parent) ([IO.Path]::GetFileNameWithoutExtension($Out) + '_parts')
New-Item -ItemType Directory -Force -Path $directory | Out-Null
$queue = New-Object System.Collections.Generic.Queue[string]
foreach ($run in $Runs) { $queue.Enqueue($run) }
$running = @(); $index = 0
while ($queue.Count -gt 0 -or $running.Count -gt 0) {
    while ($running.Count -lt $Parallel -and $queue.Count -gt 0) {
        $arguments = $queue.Dequeue(); $index++
        $part = Join-Path $directory ('part_{0:D4}.jsonl' -f $index)
        $list = @($Exe) + ($arguments -split ' ' | Where-Object { $_ }) + @("out=$part")
        $running += Start-Process -FilePath $mono -ArgumentList $list -NoNewWindow -PassThru `
            -RedirectStandardOutput "$part.out" -RedirectStandardError "$part.err"
    }
    Start-Sleep -Milliseconds 300
    $running = @($running | Where-Object { -not $_.HasExited })
}
$lines = Get-ChildItem $directory -Filter 'part_*.jsonl' | Sort-Object Name | ForEach-Object { [IO.File]::ReadAllLines($_.FullName) }
[IO.File]::AppendAllLines($Out, [string[]]$lines, (New-Object System.Text.UTF8Encoding($false)))
Write-Output "$($lines.Count) runs -> $Out"
