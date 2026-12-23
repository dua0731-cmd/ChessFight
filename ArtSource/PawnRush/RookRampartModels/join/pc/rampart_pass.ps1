# R1153 (rook rampart): puts the rampart's files into the Unity copy, runs one Unity job there, or puts the copy back.
# Only adds files of its own; the one existing file it changes (RookRampartBuilder.cs) is backed up first and restored by "back".
#   powershell -NoProfile -ExecutionPolicy Bypass -File rampart_pass.ps1 -Run put|shots|check|play|look|state|back -Pass 1
param(
    [Parameter(Mandatory = $true)][ValidateSet('put', 'shots', 'check', 'play', 'look', 'state', 'back')][string]$Run,
    [string]$Pass = '1',
    [string]$Only = '',
    [int]$Minutes = 14
)
$ErrorActionPreference = 'Stop'
$root = 'C:\Users\trews\OneDrive\Desktop\chess5555\ChessFight'
$here = Join-Path $root 'Logs\rampart_unity'
$copy = 'C:\cf-pr5\ChessFight'
$out = Join-Path $here ('out\pass' + $Pass)
$backup = Join-Path $here 'backup'
$list = Join-Path $here 'added.txt'
$builder = 'Assets/Scripts/PawnRush/RookRampartBuilder.cs'
$own = '^(Assets/Resources/RookRampart(\.meta$|/)|Assets/Art/RookRampart(\.meta$|/)|Assets/Scripts/PawnRush/RookRampart(Dressing|Light|WayDecals|Flags|Fx)\.cs(\.meta)?$|Assets/Scripts/PawnRushEditor/RookRampartPlayShots\.cs(\.meta)?$)'
New-Item -ItemType Directory -Force -Path $out, $backup | Out-Null

function Free { [math]::Round((Get-PSDrive C).Free / 1GB, 2) }
function Say([string]$t) { $line = (Get-Date -Format 'HH:mm:ss') + ' ' + $t; Write-Host $line; Add-Content -LiteralPath (Join-Path $out 'pass.txt') -Value $line -Encoding UTF8 }
function Unity-On-Copy {
    $all = Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" -ErrorAction SilentlyContinue
    @($all | Where-Object { $_.CommandLine -match 'cf-pr5' })
}
function Run-Unity([string]$name, [string]$method, [string[]]$more) {
    if (@(Unity-On-Copy).Count -gt 0) { throw 'A Unity is already open on the copy.' }
    if ((Free) -lt 3.5) { throw ('Only ' + (Free) + ' GB free on C:') }
    $exe = @('C:\Program Files\Unity\Hub\Editor\6000.3.11f1\Editor\Unity.exe', 'D:\Unity\Hub\Editor\6000.3.11f1\Editor\Unity.exe', 'D:\Unity\6000.3.11f1\Editor\Unity.exe') | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    if (-not $exe) { throw 'Unity 6000.3.11f1 was not found.' }
    $log = Join-Path $out ('unity_' + $name + '.log')
    $arguments = @('-batchmode', '-projectPath', ('"' + $copy + '"'), '-executeMethod', $method, '-logFile', ('"' + $log + '"')) + $more
    $began = Get-Date
    Say ('unity ' + $name + ' starts, C: ' + (Free) + ' GB free')
    $p = Start-Process -FilePath $exe -ArgumentList $arguments -PassThru -WindowStyle Hidden
    $null = $p.Handle
    if (-not $p.WaitForExit($Minutes * 60000)) {
        Say ('unity ' + $name + ' took more than ' + $Minutes + ' minutes: ended (process ' + $p.Id + ')')
        & taskkill.exe /PID $p.Id /T /F | Out-Null
        return 99
    }
    $p.WaitForExit()
    Say ('unity ' + $name + ' done, exit code ' + $p.ExitCode + ', ' + [int]((Get-Date) - $began).TotalSeconds + ' s, C: ' + (Free) + ' GB free')
    # What went wrong, if anything: compile errors first, then the first exceptions.
    $bad = Select-String -LiteralPath $log -Pattern 'error CS\d+|^(\w+)?Exception:|Shader error|Failed to import|\[RookRampartShots\] gave up' | Select-Object -First 25 | ForEach-Object { $_.Line.Trim() } | Select-Object -Unique
    foreach ($b in $bad) { Say ('  LOG ' + $b) }
    return $p.ExitCode
}
function Take([string]$from, [string]$to) {
    $source = Join-Path $copy $from
    if (Test-Path -LiteralPath $source) {
        New-Item -ItemType Directory -Force -Path $to | Out-Null
        Copy-Item -Path (Join-Path $source '*') -Destination $to -Recurse -Force
    } else { Say ('nothing at ' + $from) }
}

switch ($Run) {
    'state' {
        Say ('copy at ' + (& git -C $copy rev-parse --short HEAD) + ', C: ' + (Free) + ' GB free, Unity open on it: ' + @(Unity-On-Copy).Count)
        & git -C $copy status --short | Select-Object -First 20
    }
    'put' {
        if (@(Unity-On-Copy).Count -gt 0) { throw 'A Unity is open on the copy.' }
        if ((Free) -lt 4.5) { throw ('Only ' + (Free) + ' GB free on C:') }
        $kept = Join-Path $backup 'RookRampartBuilder.cs'
        if (-not (Test-Path -LiteralPath $kept)) {
            $dirty = & git -C $copy status --short
            if ($dirty) { Say 'the copy already has changes:'; $dirty | Select-Object -First 20 | ForEach-Object { Say ('  ' + $_) }; throw 'The copy is not clean: nothing was put in.' }
            Copy-Item -LiteralPath (Join-Path $copy $builder) -Destination $kept
        }
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $names = @()
        if (Test-Path -LiteralPath $list) { $names = @(Get-Content -LiteralPath $list -Encoding UTF8) }
        $zips = @(Get-ChildItem -LiteralPath $here -Filter '*.zip' | Sort-Object Name)
        foreach ($zip in $zips) {
            $z = [System.IO.Compression.ZipFile]::OpenRead($zip.FullName)
            try {
                foreach ($e in $z.Entries) {
                    if ($e.FullName.EndsWith('/')) { continue }
                    if ($e.FullName -ne $builder -and $e.FullName -notmatch $own) { throw ('unexpected file in ' + $zip.Name + ': ' + $e.FullName) }
                    $to = Join-Path $copy ($e.FullName -replace '/', '\')
                    $dir = Split-Path $to -Parent
                    if (-not (Test-Path -LiteralPath $dir)) { New-Item -ItemType Directory -Force -Path $dir | Out-Null }
                    [System.IO.Compression.ZipFileExtensions]::ExtractToFile($e, $to, $true)
                    if ($e.FullName -ne $builder) { $names += $e.FullName }
                }
            } finally { $z.Dispose() }
            Say ('put ' + $zip.Name + ' in')
        }
        $names | Sort-Object -Unique | Set-Content -LiteralPath $list -Encoding UTF8
        Say ('files of ours in the copy: ' + @(Get-Content -LiteralPath $list).Count + ', C: ' + (Free) + ' GB free')
    }
    'shots' {
        $more = @('-rrTime', '40')
        if ($Only) { $more += @('-rrShots', $Only) }
        $folder = Join-Path $copy 'Logs\RookRampartShots'
        if (Test-Path -LiteralPath $folder) { Get-ChildItem -LiteralPath $folder -File | Remove-Item -Force }
        $code = Run-Unity 'shots' 'ChessFight.PawnRush.Editor.RookRampartPlayShots.RunBatch' $more
        Take 'Logs\RookRampartShots' (Join-Path $out 'shots')
        $report = Join-Path $out 'shots\shots.txt'
        if (Test-Path -LiteralPath $report) { Get-Content -LiteralPath $report -Encoding UTF8 } else { Say 'no shots.txt'; Get-Content -LiteralPath (Join-Path $out 'unity_shots.log') -Tail 30 -Encoding UTF8 }
        Write-Output ('exit ' + $code)
    }
    'check' {
        $code = Run-Unity 'check' 'ChessFight.PawnRush.Editor.RookRampartValidation.RunBatch' @()
        Take 'Logs\RookRampartValidation' (Join-Path $out 'validation')
        $report = Join-Path $out 'validation\rampart.txt'
        if (Test-Path -LiteralPath $report) { Get-Content -LiteralPath $report -Encoding UTF8 | Where-Object { $_ -match 'FAIL|PASS|checks|failed' } | Select-Object -Last 60 }
        Write-Output ('exit ' + $code)
    }
    'play' {
        $code = Run-Unity 'play' 'ChessFight.PawnRush.Editor.RookRampartPlayCheck.RunPlayBatch' @()
        Take 'Logs\RookRampartValidation' (Join-Path $out 'validation')
        $report = Join-Path $out 'validation\play.txt'
        if (Test-Path -LiteralPath $report) { Get-Content -LiteralPath $report -Encoding UTF8 }
        Write-Output ('exit ' + $code)
    }
    'look' {
        $folder = Join-Path $out 'look'
        New-Item -ItemType Directory -Force -Path $folder | Out-Null
        $code = Run-Unity 'look' 'ChessFight.PawnRush.Editor.GfxShots.Run' @('-gfxOut', ('"' + $folder + '"'), '-gfxTag', ('pass' + $Pass), '-gfxSections', 'Early_1-5_RookRampart')
        Get-ChildItem -LiteralPath $folder -Filter 'notes_*.txt' | ForEach-Object { Get-Content -LiteralPath $_.FullName -Encoding UTF8 | Select-Object -Last 25 }
        Write-Output ('exit ' + $code)
    }
    'back' {
        if (@(Unity-On-Copy).Count -gt 0) { throw 'A Unity is open on the copy.' }
        foreach ($name in @(Get-Content -LiteralPath $list -Encoding UTF8)) {
            if ($name -notmatch $own) { Say ('left alone: ' + $name); continue }
            $file = Join-Path $copy ($name -replace '/', '\')
            if (Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file -Force }
        }
        foreach ($top in 'Assets\Resources\RookRampart', 'Assets\Art\RookRampart') {
            $dir = Join-Path $copy $top
            if ((Test-Path -LiteralPath $dir) -and @(Get-ChildItem -LiteralPath $dir -Recurse -File).Count -eq 0) { Remove-Item -LiteralPath $dir -Recurse -Force }
        }
        Copy-Item -LiteralPath (Join-Path $backup 'RookRampartBuilder.cs') -Destination (Join-Path $copy $builder) -Force
        # Unity rewrites this list when it opens: with the same words only its line ends differ, and git has them back. git's warnings about line
        # ends come as error lines, which must not stop the script here.
        $written = 'Assets/Resources/Loading/PawnRushCourse.txt'
        $ErrorActionPreference = 'Continue'
        if (@(& git -c core.safecrlf=false -C $copy status --short -- $written 2>$null).Count -gt 0) {
            if (@(& git -c core.safecrlf=false -C $copy diff --numstat -- $written 2>$null).Count -eq 0) { & git -c core.safecrlf=false -C $copy checkout -- $written 2>$null } else { Say ($written + ' has other words now: left alone') }
        }
        $ErrorActionPreference = 'Stop'
        Say ('the copy is back; git says it has ' + @(& git -C $copy status --short).Count + ' changed files, HEAD ' + (& git -C $copy rev-parse --short HEAD))
        & git -C $copy status --short | Select-Object -First 20
    }
}
