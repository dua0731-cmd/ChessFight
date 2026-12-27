# R1153 (rook rampart): runs steps of rampart_pass.ps1 one after another on a PC somebody else is using, each one only while nobody plays and no other
# Unity and no local 3D is at work.
#   powershell -NoProfile -ExecutionPolicy Bypass -File rampart_queue.ps1 -Pass 14 -Steps "open -Minutes 45; check; play; shots; walk; court -Only A,C; jpg"
# A game that starts in the middle of a step ends this script's own Unity, and the step comes again when the game is over; only the import (open) goes on,
# at the lowest priority, because half an import would leave the copy in a mess. Its Unity gives way to everything else on the PC but in the step that
# measures times (cost). What each step said is in out\pass<N>\say_<step>.txt, what the queue did in out\pass<N>\queue.txt.
param(
    [Parameter(Mandatory = $true)][string]$Pass,
    [Parameter(Mandatory = $true)][string]$Steps,
    [int]$Quiet = 3,  # so many minutes with nothing in the way before the first step, and after something was
    [int]$Patience = 180  # so many minutes of waiting in all, then it gives up
)
$ErrorActionPreference = 'Stop'
try { [Console]::OutputEncoding = [System.Text.Encoding]::UTF8 } catch { }
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$tool = Join-Path $here 'rampart_pass.ps1'
$out = Join-Path $here ('out\pass' + $Pass)
New-Item -ItemType Directory -Force -Path $out | Out-Null

# Somebody who watches the note (Get-Content -Wait) must not end the queue: the line is tried again, and at worst it is only on the screen.
function Say([string]$t) {
    $line = (Get-Date -Format 'HH:mm:ss') + ' ' + $t
    Write-Host $line
    foreach ($try in 1..20) {
        try { Add-Content -LiteralPath (Join-Path $out 'queue.txt') -Value $line -Encoding UTF8 -ErrorAction Stop; return } catch { Start-Sleep -Milliseconds 250 }
    }
}
function Running { @(Get-CimInstance Win32_Process -ErrorAction SilentlyContinue) }
function Games($all) { @($all | Where-Object { $_.Name -in 'League of Legends.exe', 'ChessFight.exe', 'ChessFightLab.exe' }) }
function Own($all) { @($all | Where-Object { $_.Name -eq 'Unity.exe' -and $_.CommandLine -match 'cf-pr5' }) }
function Others($all) { @($all | Where-Object { ($_.Name -eq 'Unity.exe' -and $_.CommandLine -notmatch 'cf-pr5') -or ($_.Name -match '^python' -and $_.CommandLine -match 'make3d|rest3d|local3d') }) }
function Names($some) { (@($some | ForEach-Object { $_.Name }) | Sort-Object -Unique) -join ', ' }

$script:waited = 0.0
# Until nothing has been in the way for so many minutes; false when the patience is at its end.
function Wait-Quiet([double]$minutes) {
    $since = Get-Date
    $last = ''
    while ($true) {
        $all = Running
        $way = Names (@(Games $all) + @(Others $all))
        if ($way) {
            if ($way -ne $last) { Say ('waits for ' + $way) }
            $since = Get-Date
        } elseif (((Get-Date) - $since).TotalMinutes -ge $minutes) { return $true }
        $last = $way
        if ($script:waited -ge $Patience) { Say ('gave up after ' + $Patience + ' minutes of waiting' + $(if ($way) { ' for ' + $way })); return $false }
        Start-Sleep -Seconds 15
        $script:waited += .25
    }
}
# One step; what came of it: the step's own exit code, or 'game' when a game ended it.
function Run-Step([string]$name, [string]$more) {
    $said = Join-Path $out ('say_' + $name + '.txt')
    $words = '-NoProfile -ExecutionPolicy Bypass -File "' + $tool + '" -Pass ' + $Pass + ' -Run ' + $name + $(if ($more) { ' ' + $more })
    $p = Start-Process -FilePath powershell.exe -ArgumentList $words -PassThru -WindowStyle Hidden -RedirectStandardOutput $said -RedirectStandardError ($said + '.err')
    $null = $p.Handle
    $stopped = $false
    $lowest = $false
    while (-not $p.WaitForExit(10000)) {
        $all = Running
        $game = Games $all
        foreach ($u in Own $all) {
            try {
                if ($game.Count -gt 0 -and $name -ne 'open') {
                    if (-not $stopped) { Say ((Names $game) + ' has started: ' + $name + ' stops and comes again later') }
                    $stopped = $true
                    & taskkill.exe /PID $u.ProcessId /T /F | Out-Null
                } elseif ($game.Count -gt 0) {
                    if (-not $lowest) { Say ((Names $game) + ' has started: the import goes on at the lowest priority') }
                    $lowest = $true
                    (Get-Process -Id $u.ProcessId).PriorityClass = 'Idle'
                } elseif ($name -ne 'cost' -and -not $lowest) { (Get-Process -Id $u.ProcessId).PriorityClass = 'BelowNormal' }
            } catch { }  # it may have ended by itself meanwhile
        }
    }
    $p.WaitForExit()
    if ($stopped) { return 'game' }
    $code = @(Get-Content -LiteralPath $said -Encoding UTF8 | Where-Object { $_ -match '^exit ' }) | Select-Object -Last 1
    if ($code) { return $code.Substring(5) }
    return [string]$p.ExitCode
}

Say ('steps: ' + $Steps)
$pause = [double]$Quiet
foreach ($step in $Steps -split ';' | ForEach-Object { $_.Trim() } | Where-Object { $_ }) {
    $name, $more = $step -split '\s+', 2
    while ($true) {
        if (-not (Wait-Quiet $pause)) { exit 3 }
        Say ($step + ' starts')
        $began = Get-Date
        $came = Run-Step $name $more
        if ($came -ne 'game') { break }
        $pause = [double]$Quiet
    }
    Say ($step + ': exit ' + $came + ', ' + [int]((Get-Date) - $began).TotalSeconds + ' s')
    if ($name -eq 'open' -and $came -ne '0') { Say 'the copy does not open: nothing more is run'; exit 2 }
    $all = Running
    $pause = $(if ((Names (@(Games $all) + @(Others $all)))) { [double]$Quiet } else { 0.0 })
}
Say 'all steps are done'
