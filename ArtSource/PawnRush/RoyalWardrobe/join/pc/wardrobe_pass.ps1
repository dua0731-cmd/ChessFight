# R1154 (royal wardrobe): puts the wardrobe's files into the Unity copy, takes its Play pictures there, or puts the copy back.
# The rampart's way (RookRampartModels/join/pc/rampart_pass.ps1), but for a copy that already holds somebody else's uncommitted changes: those are never
# touched, and "back" compares git's list with the one from before "put". The three grey-box files it changes are backed up first.
#   powershell -NoProfile -ExecutionPolicy Bypass -File wardrobe_pass.ps1 -Run put|shots|grey|state|back -Pass 1
# "put" takes files.zip beside this script, or joins it from part_01.bin, part_02.bin ... first.
param(
    [Parameter(Mandatory = $true)][ValidateSet('put', 'shots', 'grey', 'state', 'back')][string]$Run,
    [string]$Pass = '1',
    [string]$Only = '',
    [int]$Minutes = 12
)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$copy = 'C:\cf-pr5\ChessFight'
$out = Join-Path $here ('out\pass' + $Pass)
$backup = Join-Path $here 'backup'
$others = Join-Path $here 'others'
$list = Join-Path $here 'added.txt'
$before = Join-Path $here 'before.txt'
$zip = Join-Path $here 'files.zip'
# The grey box's files it changes, each with git's names for the words it may have before (main's of 2026-12-22, and 1056d726's): with others nothing is
# put in.
$changed = @{
    'Assets/Scripts/PawnRush/RoyalWardrobeBuilder.cs'        = 'b6060dbb88b235efcd4f9b6e1eabd2961680636f', '51ac433adc22e2a7d579b2abaebacf9b2f368413'
    'Assets/Scripts/PawnRush/RoyalWardrobeBuilder.Chests.cs' = 'b5efb3bb3bc8afb91ae673a086cf22c6efa399ff', '4d45187203c0f7ae7e61fb301f125fa39250a2be'
    'Assets/Scripts/PawnRush/RoyalWardrobeBuilder.North.cs'  = '1d57500a68884482bb54172df4d81e250730eebe', '04adf9f67fe3467586ed7c90acca591a40e51dff'
}
$own = '^(Assets/Resources/RoyalWardrobe(\.meta$|/)|Assets/Art/RoyalWardrobe(\.meta$|/)|Assets/Scripts/PawnRush/RoyalWardrobeDressing\.cs(\.meta)?$|Assets/Scripts/PawnRushEditor/RoyalWardrobePlayShots\.cs(\.meta)?$)'
New-Item -ItemType Directory -Force -Path $out, $backup | Out-Null

function Free { [math]::Round((Get-PSDrive C).Free / 1GB, 2) }
function Say([string]$t) { $line = (Get-Date -Format 'HH:mm:ss') + ' ' + $t; Write-Host $line; Add-Content -LiteralPath (Join-Path $out 'pass.txt') -Value $line -Encoding UTF8 }
function Kept([string]$file) { Join-Path $backup ([System.IO.Path]::GetFileName($file)) }
# git's answer as plain lines: its warnings about line ends come as error lines, which must not stop the script.
function Ask([string[]]$what) {
    $old = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    $lines = & git.exe -c core.safecrlf=false -c core.quotepath=off -C $copy @what 2>$null
    $ErrorActionPreference = $old
    @($lines | ForEach-Object { "$_" })
}
function Unity-On-Copy {
    $all = Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" -ErrorAction SilentlyContinue
    @($all | Where-Object { $_.CommandLine -match 'cf-pr5' })
}
function Shoot([string]$name, [string[]]$more) {
    if (@(Unity-On-Copy).Count -gt 0) { throw 'A Unity is already open on the copy.' }
    if ((Free) -lt 3.5) { throw ('Only ' + (Free) + ' GB free on C:') }
    $exe = @('C:\Program Files\Unity\Hub\Editor\6000.3.11f1\Editor\Unity.exe', 'D:\Unity\Hub\Editor\6000.3.11f1\Editor\Unity.exe', 'D:\Unity\6000.3.11f1\Editor\Unity.exe') | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    if (-not $exe) { throw 'Unity 6000.3.11f1 was not found.' }
    $folder = Join-Path $copy 'Logs\RoyalWardrobeShots'
    if (Test-Path -LiteralPath $folder) { Get-ChildItem -LiteralPath $folder -File | Remove-Item -Force }  # this tool's own pictures
    $log = Join-Path $out ('unity_' + $name + '.log')
    $arguments = @('-batchmode', '-projectPath', ('"' + $copy + '"'), '-executeMethod', 'ChessFight.PawnRush.Editor.RoyalWardrobePlayShots.RunBatch', '-logFile', ('"' + $log + '"')) + $more
    if ($Only) { $arguments += @('-rwShots', $Only) }
    $began = Get-Date
    Say ('unity ' + $name + ' starts, C: ' + (Free) + ' GB free')
    $p = Start-Process -FilePath $exe -ArgumentList $arguments -PassThru -WindowStyle Hidden
    $null = $p.Handle
    if (-not $p.WaitForExit($Minutes * 60000)) {
        Say ('unity ' + $name + ' took more than ' + $Minutes + ' minutes: ended (process ' + $p.Id + ')')
        & taskkill.exe /PID $p.Id /T /F | Out-Null
        return
    }
    $p.WaitForExit()
    Say ('unity ' + $name + ' done, exit code ' + $p.ExitCode + ', ' + [int]((Get-Date) - $began).TotalSeconds + ' s, C: ' + (Free) + ' GB free')
    # What went wrong, if anything: compile errors first, then the first exceptions.
    Select-String -LiteralPath $log -Pattern 'error CS\d+|^(\w+)?Exception:|Shader error|Failed to import|\[RoyalWardrobeShots\] gave up' | Select-Object -First 25 | ForEach-Object { $_.Line.Trim() } |
        Select-Object -Unique | ForEach-Object { Say ('  LOG ' + $_) }
    if (Test-Path -LiteralPath $folder) {
        New-Item -ItemType Directory -Force -Path (Join-Path $out 'shots') | Out-Null
        Copy-Item -Path (Join-Path $folder '*') -Destination (Join-Path $out 'shots') -Force
        Get-Content -LiteralPath (Join-Path $folder 'shots.txt') -Encoding UTF8
    } else { Say 'no pictures'; Get-Content -LiteralPath $log -Tail 30 -Encoding UTF8 }
}

switch ($Run) {
    'state' {
        Say ('copy at ' + (Ask @('rev-parse', '--short', 'HEAD')) + ', C: ' + (Free) + ' GB free, Unity open on it: ' + @(Unity-On-Copy).Count)
        Ask @('status', '--short') | Select-Object -First 20
    }
    'put' {
        if (@(Unity-On-Copy).Count -gt 0) { throw 'A Unity is open on the copy.' }
        if ((Free) -lt 4.5) { throw ('Only ' + (Free) + ' GB free on C:') }
        $parts = @(Get-ChildItem -LiteralPath $here -Filter 'part_*.bin' | Sort-Object Name)
        if ($parts.Count -gt 0) {
            $w = [System.IO.File]::Create($zip)
            try { foreach ($part in $parts) { $b = [System.IO.File]::ReadAllBytes($part.FullName); $w.Write($b, 0, $b.Length) } } finally { $w.Dispose() }
            Say ('files.zip joined from ' + $parts.Count + ' parts, sha256 ' + (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLower())
        }
        if (-not (Test-Path -LiteralPath $before)) {
            foreach ($file in $changed.Keys) {
                if ($changed[$file] -notcontains "$(Ask @('hash-object', $file))") { throw ('The copy has other words in ' + $file + ': nothing was put in.') }
                Copy-Item -LiteralPath (Join-Path $copy $file) -Destination (Kept $file) -Force
            }
            # Somebody else's changes: a copy of each, because Unity may write into them (PawnRushCourse.txt) while it is open.
            foreach ($line in @(Ask @('status', '--short', '-uall'))) {
                $path = $line.Substring(3).Trim('"') -replace '/', '\'
                if (-not (Test-Path -LiteralPath (Join-Path $copy $path) -PathType Leaf)) { continue }
                New-Item -ItemType Directory -Force -Path (Split-Path (Join-Path $others $path) -Parent) | Out-Null
                Copy-Item -LiteralPath (Join-Path $copy $path) -Destination (Join-Path $others $path) -Force
            }
            [System.IO.File]::WriteAllLines($before, [string[]](Ask @('status', '--short')))
        }
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $names = @()
        if (Test-Path -LiteralPath $list) { $names = @(Get-Content -LiteralPath $list -Encoding UTF8) }
        $z = [System.IO.Compression.ZipFile]::OpenRead($zip)
        try {
            $files = @($z.Entries | Where-Object { -not $_.FullName.EndsWith('/') })
            foreach ($e in $files) { if (-not $changed.ContainsKey($e.FullName) -and $e.FullName -notmatch $own) { throw ('unexpected file: ' + $e.FullName) } }
            $names += @($files | Where-Object { -not $changed.ContainsKey($_.FullName) } | ForEach-Object { $_.FullName })
            $names | Sort-Object -Unique | Set-Content -LiteralPath $list -Encoding UTF8
            foreach ($e in $files) {
                $to = Join-Path $copy ($e.FullName -replace '/', '\')
                New-Item -ItemType Directory -Force -Path (Split-Path $to -Parent) | Out-Null
                [System.IO.Compression.ZipFileExtensions]::ExtractToFile($e, $to, $true)
            }
        } finally { $z.Dispose() }
        Say ('files in the copy: ' + $files.Count + ', C: ' + (Free) + ' GB free')
    }
    'shots' { Shoot 'shots' @('-rwTime', '30') }
    'grey' { Shoot 'grey' @('-rwGrey', '-rwTime', '30') }
    'back' {
        if (@(Unity-On-Copy).Count -gt 0) { throw 'A Unity is open on the copy.' }
        if (-not (Test-Path -LiteralPath $before)) { throw 'Nothing was put in.' }
        foreach ($name in @(Get-Content -LiteralPath $list -Encoding UTF8)) {
            if ($name -notmatch $own) { Say ('left alone: ' + $name); continue }
            $file = Join-Path $copy ($name -replace '/', '\')
            if (Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file -Force }
        }
        foreach ($top in 'Assets\Resources\RoyalWardrobe', 'Assets\Art\RoyalWardrobe') {
            $dir = Join-Path $copy $top
            if ((Test-Path -LiteralPath $dir) -and @(Get-ChildItem -LiteralPath $dir -Recurse -File).Count -eq 0) { Remove-Item -LiteralPath $dir -Recurse -Force }
        }
        foreach ($file in $changed.Keys) { Copy-Item -LiteralPath (Kept $file) -Destination (Join-Path $copy $file) -Force }
        foreach ($f in @(Get-ChildItem -LiteralPath $others -Recurse -File -ErrorAction SilentlyContinue)) {
            $file = Join-Path $copy $f.FullName.Substring($others.Length + 1)
            if ((Test-Path -LiteralPath $file) -and (Get-FileHash -LiteralPath $file).Hash -eq (Get-FileHash -LiteralPath $f.FullName).Hash) { continue }
            Copy-Item -LiteralPath $f.FullName -Destination $file -Force
            Say ('put back as it was: ' + $f.Name)
        }
        $was = @(Get-Content -LiteralPath $before -Encoding UTF8)
        $now = @(Ask @('status', '--short'))
        $other = @(Compare-Object $was $now | ForEach-Object { $_.SideIndicator + ' ' + $_.InputObject })
        if ($other.Count -eq 0) { Remove-Item -LiteralPath $list, $before -Force; Say 'the copy is as it was' } else { Say 'the copy differs from before:'; $other | ForEach-Object { Say ('  ' + $_) } }
    }
}
