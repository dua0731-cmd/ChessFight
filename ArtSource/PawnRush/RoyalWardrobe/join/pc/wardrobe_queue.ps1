# R1154 (royal wardrobe): runs steps of wardrobe_pass.ps1 one after another on a PC somebody else is using, each one only while nobody plays and no other Unity and
# no local 3D is at work. After the rook rampart's rampart_queue.ps1 (R1153); this one takes its steps from a file that may grow while it runs:
#   powershell -NoProfile -ExecutionPolicy Bypass -File wardrobe_queue.ps1
# steps.txt beside it, a step a line: "<number> <mode> [arguments]", e.g. "3 shots -Pass 1 -Only w1,w2". Every number is run once, in the file's order, only
# wardrobe_pass.ps1's own modes, no other program. "end" ends it; so do six hours without a step.
# A game that starts in the middle of a step ends this script's own Unity, and the step comes again when the game is over; only the import (open) goes on, at the
# lowest priority, because half an import would leave the copy in a mess. Its Unity gives way to everything else on the PC but while it measures times.
# What each step said is in said\<number>_<mode>.txt, what the queue did in queue.txt.
$ErrorActionPreference = 'Stop'
# Started from PowerShell 7, Windows PowerShell gets 7's folder of commands and then does not find its own (Get-FileHash).
if ($PSVersionTable.PSVersion.Major -lt 6) { $env:PSModulePath = "$env:ProgramFiles\WindowsPowerShell\Modules;$env:SystemRoot\System32\WindowsPowerShell\v1.0\Modules" }
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$tool = Join-Path $here 'wardrobe_pass.ps1'
$list = Join-Path $here 'steps.txt'
$said = Join-Path $here 'said'
New-Item -ItemType Directory -Force -Path $said | Out-Null

# Somebody who reads the note must not end the queue: the line is tried again.
function Say([string]$t) {
    $line = (Get-Date -Format 'HH:mm:ss') + ' ' + $t
    foreach ($try in 1..20) {
        try { Add-Content -LiteralPath (Join-Path $here 'queue.txt') -Value $line -Encoding UTF8 -ErrorAction Stop; return } catch { Start-Sleep -Milliseconds 250 }
    }
}
function Running { @(Get-CimInstance Win32_Process -ErrorAction SilentlyContinue) }
function Games($all) { @($all | Where-Object { $_.Name -in 'League of Legends.exe', 'ChessFight.exe', 'ChessFightLab.exe' }) }
function Own($all) { @($all | Where-Object { $_.Name -eq 'Unity.exe' -and $_.CommandLine -match 'cf-pr5' }) }
function Others($all) { @($all | Where-Object { ($_.Name -eq 'Unity.exe' -and $_.CommandLine -notmatch 'cf-pr5') -or ($_.Name -match '^python' -and $_.CommandLine -match 'make3d|rest3d|local3d|run3d') }) }
function Names($some) { (@($some | ForEach-Object { $_.Name }) | Sort-Object -Unique) -join ', ' }

# Until nothing has been in the way for so many minutes (0: at once, if nothing is there now).
function Wait-Quiet([double]$minutes) {
    $since = Get-Date
    $last = ''
    while ($true) {
        $all = Running
        $way = Names (@(Games $all) + @(Others $all))
        if ($way) {
            if ($way -ne $last) { Say ('waits for ' + $way) }
            $since = Get-Date
            $minutes = [math]::Max($minutes, 2)
        } elseif (((Get-Date) - $since).TotalMinutes -ge $minutes) { return }
        $last = $way
        Start-Sleep -Seconds 10
    }
}
# One step; what came of it: the step's own exit code, or 'game' when a game ended it.
function Run-Step([string]$number, [string]$mode, [string]$more) {
    $note = Join-Path $said ($number + '_' + $mode + '.txt')
    $words = '-NoProfile -ExecutionPolicy Bypass -File "' + $tool + '" -Run ' + $mode + $(if ($more) { ' ' + $more })
    $p = Start-Process -FilePath powershell.exe -ArgumentList $words -PassThru -WindowStyle Hidden -RedirectStandardOutput $note -RedirectStandardError ($note + '.err')
    $null = $p.Handle
    $stopped = $false
    $lowest = $false
    while (-not $p.WaitForExit(5000)) {
        $all = Running
        $game = Games $all
        foreach ($u in Own $all) {
            try {
                if ($game.Count -gt 0 -and $mode -ne 'open') {
                    if (-not $stopped) { Say ((Names $game) + ' has started: ' + $mode + ' stops and comes again later') }
                    $stopped = $true
                    & taskkill.exe /PID $u.ProcessId /T /F | Out-Null
                } elseif ($game.Count -gt 0) {
                    if (-not $lowest) { Say ((Names $game) + ' has started: the import goes on at the lowest priority') }
                    $lowest = $true
                    (Get-Process -Id $u.ProcessId).PriorityClass = 'Idle'
                } elseif ($more -notmatch '-Time' -and -not $lowest) { (Get-Process -Id $u.ProcessId).PriorityClass = 'BelowNormal' }
            } catch { }  # it may have ended by itself meanwhile
        }
    }
    $p.WaitForExit()
    if ($stopped) { return 'game' }
    $code = @(Get-Content -LiteralPath $note -Encoding UTF8 | Where-Object { $_ -match '^exit ' }) | Select-Object -Last 1
    if ($code) { return $code.Substring(5) }
    return [string]$p.ExitCode
}

Say ('the queue runs, process ' + $PID)
$done = @{}
foreach ($line in @(Get-Content -LiteralPath (Join-Path $here 'done.txt') -ErrorAction SilentlyContinue)) { $done[$line.Trim()] = $true }
$idle = Get-Date
while (((Get-Date) - $idle).TotalHours -lt 6) {
    $next = $null
    $end = $false
    foreach ($line in @(Get-Content -LiteralPath $list -Encoding UTF8 -ErrorAction SilentlyContinue)) {
        if ($line.Trim() -eq 'end') { $end = $true; break }
        if ($line -match '^\s*(\d+)\s+(take|put|open|shots|check|clip|bots|build|built|jpg|state|back)((\s+[\w\-.,/]+)*)\s*$' -and -not $done[$Matches[1]]) { $next = @($Matches[1], $Matches[2], $Matches[3].Trim()); break }
    }
    if ($next) {
        $number, $mode, $more = $next
        Wait-Quiet 0
        Say ($number + ' ' + $mode + ' ' + $more + ' starts')
        $began = Get-Date
        $came = Run-Step $number $mode $more
        if ($came -ne 'game') {
            Say ($number + ' ' + $mode + ': exit ' + $came + ', ' + [int]((Get-Date) - $began).TotalSeconds + ' s')
            $done[$number] = $true
            Add-Content -LiteralPath (Join-Path $here 'done.txt') -Value $number
        }
        $idle = Get-Date
    } elseif ($end) { break } else { Start-Sleep -Seconds 4 }
}
Say 'the queue ends'
