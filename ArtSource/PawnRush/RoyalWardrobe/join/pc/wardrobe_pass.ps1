# R1154 (royal wardrobe): borrows the shared Unity copy for a commit of the work branch, lays the models and pictures over it that are not in the repository, runs
# one Unity job there, and gives the copy back exactly as it was found (its branch, its commit and its changed files, all checked by their hashes). After the rook
# rampart's rampart_pass.ps1 (R1153).
#   powershell -NoProfile -ExecutionPolicy Bypass -File wardrobe_pass.ps1 -Run take|put|open|shots|check|jpg|state|back -Pass 1 [-Commit <sha>] [-Only w1,w2] [-Tries tries.txt] [-Layers]
# take: write down and keep what the copy holds, then stand it on the commit; once more with another commit later on
# put: unpack pass<N>_*.zip of this folder; open: let Unity compile and import
# shots: pictures in Play (RoyalWardrobePlayShots): of the places -Only or of all; -Tries: under other light, as that file of this folder says; -Layers: every kind of
#   lamp by itself, in linear light, to be mixed outside; -Grey: the grey box; -Pawns: with white and black pawns in them; -Time <n>: how long a picture takes, the middle one of n;
#   -Sounds: no pictures, but which sounds begin when
# check: the course's own checks (RoyalWardrobeValidation); jpg: a run's pictures once more as one file to send (shots does it by itself): out\pass<N>\<Name>.zip
param(
    [Parameter(Mandatory = $true)][ValidateSet('take', 'put', 'open', 'shots', 'check', 'jpg', 'state', 'back')][string]$Run,
    [string]$Pass = '1',
    [string]$Commit = '',
    [string]$Only = '',
    [string]$Tries = '',
    [string]$Name = 'shots',
    [string]$Time = '0',
    [switch]$Layers,
    [switch]$Grey,
    [switch]$Pawns,
    [switch]$Sounds,
    [int]$Minutes = 25,
    [string]$Root = 'C:\Users\trews\OneDrive\Desktop\chess5555\ChessFight',
    [string]$Copy = 'C:\cf-pr5\ChessFight'
)
$ErrorActionPreference = 'Stop'
# Started from PowerShell 7, Windows PowerShell gets 7's folder of commands and then does not find its own (Get-FileHash).
if ($PSVersionTable.PSVersion.Major -lt 6) { $env:PSModulePath = "$env:ProgramFiles\WindowsPowerShell\Modules;$env:SystemRoot\System32\WindowsPowerShell\v1.0\Modules" }
try { [Console]::OutputEncoding = [System.Text.Encoding]::UTF8 } catch { }  # without a console there is nothing to set
$here = Join-Path $Root 'Logs\wardrobe_pass'
$out = Join-Path $here ('out\pass' + $Pass)
$kept = Join-Path $here 'kept'
$ticket = Join-Path $kept 'ticket.json'
$branch = 'claude/project-thread-wgvtp0'
$ours = @('Assets/Resources/RoyalWardrobe', 'Assets/Resources/RoyalWardrobeSfx', 'Assets/Art/RoyalWardrobe', 'Assets/Resources/RoyalWardrobe.meta', 'Assets/Resources/RoyalWardrobeSfx.meta', 'Assets/Art/RoyalWardrobe.meta')  # nothing but the wardrobe's own files is there
$own = '^(Assets/Resources/RoyalWardrobe(Sfx)?(\.meta$|/)|Assets/Art/RoyalWardrobe(\.meta$|/))'
New-Item -ItemType Directory -Force -Path $out | Out-Null

function Free { [math]::Round((Get-PSDrive C).Free / 1GB, 2) }
function Say([string]$t) { $line = (Get-Date -Format 'HH:mm:ss') + ' ' + $t; Write-Host $line; Add-Content -LiteralPath (Join-Path $out 'pass.txt') -Value $line -Encoding UTF8 }
# git with its messages as plain lines; a failure stops the script.
function Git-Copy([string[]]$what) {
    $old = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'  # git tells its progress on the error channel
    $said = @(& git -c core.quotepath=false -c core.safecrlf=false -C $Copy $what 2>&1 | ForEach-Object { "$_" })
    $code = $LASTEXITCODE
    $ErrorActionPreference = $old
    if ($code -ne 0) { throw ('git ' + ($what -join ' ') + ' ended with ' + $code + ': ' + (($said | Select-Object -Last 6) -join ' / ')) }
    $said
}
# "XY name" for every changed or new file; git puts names with a space into quotation marks.
function Dirty { @(Git-Copy @('status', '--porcelain', '-uall') | Where-Object { $_ -match '^.. ' } | ForEach-Object { $_.Substring(0, 3) + $_.Substring(3).Trim('"') }) }
function Hash([string]$path) { (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash }
function In-Copy([string]$name) { Join-Path $Copy ($name -replace '/', '\') }
function In-Kept([string]$name) { Join-Path (Join-Path $kept 'files') ($name -replace '/', '\') }
function Unity-On-Copy {
    $all = Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" -ErrorAction SilentlyContinue
    @($all | Where-Object { $_.CommandLine -match 'cf-pr5' })
}
function Nobody-There { if (@(Unity-On-Copy).Count -gt 0) { throw 'A Unity is open on the copy.' } }
function Run-Unity([string]$job, [string[]]$more) {
    Nobody-There
    if (-not (Test-Path -LiteralPath $ticket)) { throw 'The copy has not been taken (-Run take).' }
    if ((Free) -lt 6) { throw ('Only ' + (Free) + ' GB free on C:') }
    $exe = @('C:\Program Files\Unity\Hub\Editor\6000.3.11f1\Editor\Unity.exe', 'D:\Unity\Hub\Editor\6000.3.11f1\Editor\Unity.exe', 'D:\Unity\6000.3.11f1\Editor\Unity.exe') | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    if (-not $exe) { throw 'Unity 6000.3.11f1 was not found.' }
    $log = Join-Path $out ('unity_' + $job + '.log')
    $arguments = @('-batchmode', '-projectPath', ('"' + $Copy + '"'), '-logFile', ('"' + $log + '"')) + $more
    $began = Get-Date
    Say ('unity ' + $job + ' starts, C: ' + (Free) + ' GB free')
    $p = Start-Process -FilePath $exe -ArgumentList $arguments -PassThru -WindowStyle Hidden
    $null = $p.Handle
    if (-not $p.WaitForExit($Minutes * 60000)) {
        Say ('unity ' + $job + ' took more than ' + $Minutes + ' minutes: ended (process ' + $p.Id + ')')
        & taskkill.exe /PID $p.Id /T /F | Out-Null
        return 99
    }
    $p.WaitForExit()
    Say ('unity ' + $job + ' done, exit code ' + $p.ExitCode + ', ' + [int]((Get-Date) - $began).TotalSeconds + ' s, C: ' + (Free) + ' GB free')
    # What went wrong, if anything, and what the wardrobe's own scripts said.
    $bad = Select-String -LiteralPath $log -Encoding UTF8 -Pattern 'error CS\d+|^(\w+\.)*\w*Exception:|Shader error|Shader warning in .ChessFight/Royal|Failed to import|\[RoyalWardrobe\w*\]' | ForEach-Object { $_.Line.Trim() } | Select-Object -Unique | Select-Object -First 60
    foreach ($b in $bad) { Say ('  LOG ' + $b) }
    return $p.ExitCode
}
function Take([string]$from, [string]$to) {
    $source = Join-Path $Copy $from
    if (Test-Path -LiteralPath $source) {
        New-Item -ItemType Directory -Force -Path $to | Out-Null
        Copy-Item -Path (Join-Path $source '*') -Destination $to -Recurse -Force
    } else { Say ('nothing at ' + $from) }
}
# One file to send of what a run made: its pictures as jpg, its layers (exr) and its report.
function Pack([string]$run) {
    Add-Type -AssemblyName System.Drawing, System.IO.Compression, System.IO.Compression.FileSystem
    $from = Join-Path $out $run
    $to = Join-Path $out ($run + '.zip')
    if (Test-Path -LiteralPath $to) { Remove-Item -LiteralPath $to -Force }
    $kind = [System.Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object { $_.MimeType -eq 'image/jpeg' }
    $quality = New-Object System.Drawing.Imaging.EncoderParameters 1
    $quality.Param[0] = New-Object System.Drawing.Imaging.EncoderParameter ([System.Drawing.Imaging.Encoder]::Quality, [long]95)
    $z = [System.IO.Compression.ZipFile]::Open($to, 'Create')
    try {
        foreach ($f in Get-ChildItem -LiteralPath $from -File) {
            if ($f.Extension -ne '.png') {
                $null = [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($z, $f.FullName, $f.Name, 'NoCompression')
                continue
            }
            $image = [System.Drawing.Image]::FromFile($f.FullName)
            $into = $z.CreateEntry($f.BaseName + '.jpg', 'NoCompression').Open()
            try {
                $memory = New-Object System.IO.MemoryStream  # the encoder wants to go back and forth, an entry cannot
                $image.Save($memory, $kind, $quality)
                $memory.WriteTo($into)
            } finally { $into.Dispose(); $image.Dispose() }
        }
    } finally { $z.Dispose() }
    Say ('packed ' + $run + '.zip, ' + [math]::Round((Get-Item -LiteralPath $to).Length / 1MB, 1) + ' MB')
}

switch ($Run) {
    'state' {
        Say ('copy at ' + (Git-Copy @('rev-parse', '--short', 'HEAD')) + ', taken: ' + (Test-Path -LiteralPath $ticket) + ', C: ' + (Free) + ' GB free, Unity open on it: ' + @(Unity-On-Copy).Count)
        Dirty | Select-Object -First 20
    }
    'take' {
        Nobody-There
        if (-not $Commit) { throw 'Which commit? (-Commit)' }
        if ((Free) -lt 8) { throw ('Only ' + (Free) + ' GB free on C:') }
        if (-not (Test-Path -LiteralPath $ticket)) {
            # Kept files without a ticket: a take that broke off before it changed anything in the copy (the ticket comes first). They are put aside.
            if (Test-Path -LiteralPath $kept) { Move-Item -LiteralPath $kept -Destination ($kept + '_unfinished_' + (Get-Date -Format 'HHmmss')) }
            New-Item -ItemType Directory -Force -Path $kept | Out-Null
            $was = @(Git-Copy @('branch', '--show-current')) -join ''
            $files = @()
            foreach ($line in Dirty) {
                $state = $line.Substring(0, 2)
                $file = $line.Substring(3)
                if ($state -ne ' M' -and $state -ne '??') { throw ('a change of a kind this script does not keep: ' + $line) }
                $to = In-Kept $file
                New-Item -ItemType Directory -Force -Path (Split-Path $to -Parent) | Out-Null
                Copy-Item -LiteralPath (In-Copy $file) -Destination $to
                $hash = Hash (In-Copy $file)
                if ((Hash $to) -ne $hash) { throw ($file + ' was not kept whole') }
                $files += [pscustomobject]@{ state = $state; name = $file; hash = $hash }
            }
            $note = [pscustomobject]@{ branch = $was; head = (@(Git-Copy @('rev-parse', 'HEAD')) -join ''); files = $files; taken = (Get-Date -Format 's') }
            ConvertTo-Json -InputObject $note -Depth 4 | Set-Content -LiteralPath $ticket -Encoding UTF8
            Say ('kept: branch "' + $note.branch + '", commit ' + $note.head + ', ' + $files.Count + ' changed files')
            foreach ($f in $files) {
                if ($f.state -ne '??') { continue }
                Remove-Item -LiteralPath (In-Copy $f.name) -Force
                $dir = Split-Path (In-Copy $f.name) -Parent
                if (@(Get-ChildItem -LiteralPath $dir -Recurse).Count -eq 0) { Remove-Item -LiteralPath $dir -Force }
            }
        }
        Git-Copy @('fetch', 'origin', $branch) | Out-Null
        Git-Copy @('merge-base', '--is-ancestor', $Commit, 'FETCH_HEAD') | Out-Null
        Git-Copy @('lfs', 'fetch', 'origin', $Commit) | Select-Object -Last 1
        Git-Copy @('checkout', '--force', '--detach', $Commit) | Select-Object -Last 1
        $left = @(Dirty | Where-Object { $_.Substring(3) -notmatch $own })
        Say ('the copy stands on ' + (Git-Copy @('rev-parse', '--short', 'HEAD')) + ', changed files that are not the wardrobe''s: ' + $left.Count + ', C: ' + (Free) + ' GB free')
        $left | Select-Object -First 20
    }
    'put' {
        Nobody-There
        if (-not (Test-Path -LiteralPath $ticket)) { throw 'The copy has not been taken (-Run take).' }
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $zips = @(Get-ChildItem -LiteralPath $here -Filter ('pass' + $Pass + '_*.zip') | Sort-Object Name)
        if ($zips.Count -eq 0) { throw ('no pass' + $Pass + '_*.zip in ' + $here) }
        $names = @()
        foreach ($zip in $zips) {
            $z = [System.IO.Compression.ZipFile]::OpenRead($zip.FullName)
            try {
                foreach ($e in $z.Entries) {
                    if ($e.FullName.EndsWith('/')) { continue }
                    if ($e.FullName -notmatch $own -or $e.FullName -match '\.\.') { throw ('unexpected file in ' + $zip.Name + ': ' + $e.FullName) }
                    $to = In-Copy $e.FullName
                    New-Item -ItemType Directory -Force -Path (Split-Path $to -Parent) | Out-Null
                    [System.IO.Compression.ZipFileExtensions]::ExtractToFile($e, $to, $true)
                    $names += $e.FullName
                }
            } finally { $z.Dispose() }
            Say ('put ' + $zip.Name + ' in')
        }
        # a file too large for one zip comes in pieces
        foreach ($first in @($names | Where-Object { $_ -like '*.part1' })) {
            $whole = $first -replace '\.part1$', ''
            $to = [System.IO.File]::Create((In-Copy $whole))
            try {
                for ($i = 1; Test-Path -LiteralPath (In-Copy ($whole + '.part' + $i)); $i++) {
                    $piece = In-Copy ($whole + '.part' + $i)
                    $from = [System.IO.File]::OpenRead($piece)
                    try { $from.CopyTo($to) } finally { $from.Dispose() }
                    Remove-Item -LiteralPath $piece -Force
                }
            } finally { $to.Dispose() }
            Say ('joined ' + $whole + ', ' + (Get-Item -LiteralPath (In-Copy $whole)).Length + ' bytes, sha256 ' + (Get-FileHash -Algorithm SHA256 -LiteralPath (In-Copy $whole)).Hash.Substring(0, 12).ToLower())
        }
        Say ('files put in: ' + @($names | Sort-Object -Unique).Count + ', C: ' + (Free) + ' GB free')
    }
    'open' { Write-Output ('exit ' + (Run-Unity 'open' @('-quit'))) }
    'shots' {
        $more = @('-executeMethod', 'ChessFight.PawnRush.Editor.RoyalWardrobePlayShots.RunBatch', '-rwTime', $Time)
        if ($Only) { $more += @('-rwShots', $Only) }
        if ($Tries) { $more += @('-rwTries', ('"' + (Join-Path $here $Tries) + '"')) }
        if ($Layers) { $more += '-rwLayers' }
        if ($Grey) { $more += '-rwGrey' }
        if ($Pawns) { $more += '-rwPawns' }
        if ($Sounds) { $more += '-rwSounds' }
        $folder = Join-Path $Copy 'Logs\RoyalWardrobeShots'
        if (Test-Path -LiteralPath $folder) { Get-ChildItem -LiteralPath $folder -File | Remove-Item -Force }
        $code = Run-Unity $Name $more
        Take 'Logs\RoyalWardrobeShots' (Join-Path $out $Name)
        Pack $Name
        $report = Join-Path $out ($Name + '\shots.txt')
        if (Test-Path -LiteralPath $report) { Get-Content -LiteralPath $report -Encoding UTF8 } else { Say 'no shots.txt'; Get-Content -LiteralPath (Join-Path $out ('unity_' + $Name + '.log')) -Tail 40 -Encoding UTF8 }
        Write-Output ('exit ' + $code)
    }
    'check' {
        $code = Run-Unity 'check' @('-executeMethod', 'ChessFight.PawnRush.Editor.RoyalWardrobeValidation.RunBatch')
        Select-String -LiteralPath (Join-Path $out 'unity_check.log') -Encoding UTF8 -Pattern 'FAIL|PASS' | ForEach-Object { $_.Line.Trim() } | Select-Object -Last 60
        Write-Output ('exit ' + $code)
    }
    'jpg' { Pack $Name }
    'back' {
        Nobody-There
        if (-not (Test-Path -LiteralPath $ticket)) { throw 'There is no ticket: the copy was not taken by this script.' }
        $note = Get-Content -LiteralPath $ticket -Raw -Encoding UTF8 | ConvertFrom-Json
        Git-Copy (@('clean', '-fdq', '--') + $ours) | Out-Null
        if ($note.branch) { Git-Copy @('checkout', '--force', $note.branch) | Select-Object -Last 1 } else { Git-Copy @('checkout', '--force', '--detach', $note.head) | Select-Object -Last 1 }
        foreach ($top in $ours) {  # git leaves folders that are empty but for what it does not know
            $dir = In-Copy $top
            if ((Test-Path -LiteralPath $dir -PathType Container) -and @(Get-ChildItem -LiteralPath $dir -Recurse -File).Count -eq 0) { Remove-Item -LiteralPath $dir -Recurse -Force }
        }
        foreach ($f in @($note.files)) {
            $to = In-Copy $f.name
            New-Item -ItemType Directory -Force -Path (Split-Path $to -Parent) | Out-Null
            Copy-Item -LiteralPath (In-Kept $f.name) -Destination $to -Force
            if ((Hash $to) -ne $f.hash) { throw ($f.name + ' did not come back as it was') }
        }
        $head = @(Git-Copy @('rev-parse', 'HEAD')) -join ''
        $now = @(Dirty | Sort-Object)
        $then = @(@($note.files) | ForEach-Object { $_.state + ' ' + $_.name } | Sort-Object)
        if ($head -ne $note.head) { throw ('the copy stands on ' + $head + ', it was on ' + $note.head) }
        if (($now -join '|') -ne ($then -join '|')) { Say 'other changed files than before:'; $now; throw 'The copy is not as it was.' }
        Move-Item -LiteralPath $kept -Destination ($kept + '_' + (Get-Date -Format 'MMdd_HHmm'))
        Say ('the copy is back: branch "' + $note.branch + '", commit ' + $head + ', the same ' + $then.Count + ' changed files, C: ' + (Free) + ' GB free')
    }
}
