# R1154 (royal wardrobe): borrows the shared Unity copy for a commit of the work branch, lays the models and pictures over it that are not in the repository, runs
# one Unity job there, and gives the copy back exactly as it was found (its branch, its commit and its changed files, all checked by their hashes). After the rook
# rampart's rampart_pass.ps1 (R1153).
#   powershell -NoProfile -ExecutionPolicy Bypass -File wardrobe_pass.ps1 -Run take|put|open|shots|check|clip|bots|build|built|film|store|shader|jpg|state|back -Pass 1 [-Commit <sha>] [-Only w1,w2] [-Tries tries.txt] [-Layers]
# take: write down and keep what the copy holds, then stand it on the commit; once more with another commit later on
# put: unpack pass<N>_*.zip of this folder; open: let Unity compile and import
# shots: pictures in Play (RoyalWardrobePlayShots): of the places -Only or of all; -Tries: under other light, as that file of this folder says; -Layers: every kind of
#   lamp by itself, in linear light, to be mixed outside; -Grey: the grey box; -Pawns: with white and black pawns in them; -Time <n>: how long a picture takes, the middle one of n;
#   -Sounds: no pictures, but which sounds begin when
# check: the course's own checks (RoyalWardrobeValidation: as built, then in Play); clip: where the follow camera sees into a model, without and with its own walls
#   (CameraShells), every -Cell metres; bots: twelve pawns cross the course (RoyalWardrobeBotTest);
# build: the game itself (a release build) with this commit, moved to -Builds as <day>-<Name>-<time>, with a shortcut that starts it on DirectX 11 (on DirectX 12 this
#   Unity can close by itself); built: that game, without its Steam file, photographs bots on their way through the wardrobe (what the Editor draws, a build can still
#   lose: a shader's variants, a model that cannot be read); with -Keep all of these pictures stay in out\pass<N>\film, thirty to a second;
# film: of those every fifteenth as one file to send (film.zip), or the stretches -Cuts names (s7_31_150,s9_1_90: the seventh moment's 31st to 150th; cuts.zip);
#   -Cuts none: they are thrown away
# store: the models, pictures, sounds and light data that lie in the copy go up to GitHub's store for large files (LFS), which the cloud container cannot reach; no commit
#   and no push of a branch: the commit that names them is made in the container afterwards. out\pass<N>\store.txt: every file with its sum and size
# shader: how long the DirectX 11 compiler takes for the flat shader texts of out\pass<N>\<Name>.zip (shader_time.ps1): <Name>.txt
# jpg: a run's pictures once more as one file to send (shots does it by itself): out\pass<N>\<Name>.zip
param(
    [Parameter(Mandatory = $true)][ValidateSet('take', 'put', 'open', 'shots', 'check', 'clip', 'bots', 'build', 'built', 'film', 'store', 'shader', 'jpg', 'state', 'back')][string]$Run,
    [string]$Job = '',  # a mode by its name for a queue that was started before it knew that mode: check -Job clip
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
    [string]$Cell = '1',
    [string]$Seed = '5001',
    [string]$At = '2,8,14,20,28,36,44,54,64,76,88,100,115,130,145,165',  # built: the seconds of the race when another bot is looked at
    [switch]$Keep,
    [string]$Cuts = '',
    [string]$Builds = 'C:\Users\trews\OneDrive\Desktop\chess5555\Builds',
    [string]$Root = 'C:\Users\trews\OneDrive\Desktop\chess5555\ChessFight',
    [string]$Copy = 'C:\cf-pr5\ChessFight'
)
$ErrorActionPreference = 'Stop'
if ($Job) { $Run = $Job }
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
function Say([string]$t) {  # the note may be open in somebody's window: tried again, never a reason to stop
    $line = (Get-Date -Format 'HH:mm:ss') + ' ' + $t
    Write-Host $line
    foreach ($try in 1..20) {
        try { Add-Content -LiteralPath (Join-Path $out 'pass.txt') -Value $line -Encoding UTF8 -ErrorAction Stop; return } catch { Start-Sleep -Milliseconds 250 }
    }
}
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
# What a tool has written into a folder of the copy's Logs since then; whatever lay there before stays and is nobody's of this run.
function Take-New([string]$from, [string]$to, [datetime]$since) {
    New-Item -ItemType Directory -Force -Path $to | Out-Null
    Get-ChildItem -LiteralPath $to -File | Remove-Item -Force
    $source = Join-Path $Copy $from
    if (Test-Path -LiteralPath $source) { Get-ChildItem -LiteralPath $source -File | Where-Object { $_.LastWriteTime -ge $since } | Copy-Item -Destination $to -Force } else { Say ('nothing at ' + $from) }
}
function Tell([string]$report, [int]$most) {
    if (Test-Path -LiteralPath $report) { Get-Content -LiteralPath $report -Encoding UTF8 -TotalCount $most | ForEach-Object { if ($_.Length -gt 600) { $_.Substring(0, 600) } else { $_ } } } else { Say ('no ' + (Split-Path $report -Leaf)) }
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
                $null = [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($z, $f.FullName, $f.Name, $(if ($f.Extension -in '.txt', '.csv', '.log', '.json') { 'Optimal' } else { 'NoCompression' }))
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
        $began = Get-Date
        $codes = @(Run-Unity 'check_edit' @('-executeMethod', 'ChessFight.PawnRush.Editor.RoyalWardrobeValidation.RunEditBatch'))
        $codes += Run-Unity 'check_play' @('-executeMethod', 'ChessFight.PawnRush.Editor.RoyalWardrobeValidation.RunPlayBatch', '-wardrobeNoCapture')
        Take-New 'Logs\RoyalWardrobeValidation' (Join-Path $out 'check') $began
        foreach ($report in 'wardrobe_edit.txt', 'wardrobe_play.txt') { Tell (Join-Path $out ('check\' + $report)) 200 }
        Write-Output ('exit ' + ($codes -join ' and '))
    }
    'clip' {
        $Minutes = [math]::Max($Minutes, 28)  # the tool itself gives up after 25
        $began = Get-Date
        $scan = @('-executeMethod', 'ChessFight.PawnRush.Editor.PawnRushCameraClip.RunBatch', '-ccMaps', 'RoyalWardrobe', '-ccPictures', '10', '-ccCell', $Cell)
        $codes = @(Run-Unity 'clip_before' ($scan + '-ccNoBlockers'))
        $codes += Run-Unity 'clip_after' $scan
        Take-New 'Logs\CameraClip' (Join-Path $out 'clip') $began
        Pack 'clip'
        foreach ($report in 'RoyalWardrobe_noblock.txt', 'RoyalWardrobe.txt') { Tell (Join-Path $out ('clip\' + $report)) 40 }
        Write-Output ('exit ' + ($codes -join ' and '))
    }
    'bots' {
        $began = Get-Date
        $code = Run-Unity 'bots' @('-executeMethod', 'ChessFight.PawnRush.Editor.RoyalWardrobeBotTest.RunPlayBatch', '-wardrobeBotRuns', '1', '-wardrobeBotNoCapture')
        Take-New 'Logs\RoyalWardrobeBots' (Join-Path $out 'bots') $began
        Pack 'bots'
        Tell (Join-Path $out 'bots\report.txt') 120
        Write-Output ('exit ' + $code)
    }
    'build' {
        Nobody-There
        if (-not (Test-Path -LiteralPath $ticket)) { throw 'The copy has not been taken (-Run take).' }
        if ((Free) -lt 14) { throw ('Only ' + (Free) + ' GB free on C:, a build takes 6 and leaves a cache of its own') }
        $Minutes = [math]::Max($Minutes, 40)  # the first one of a copy compiles every shader
        $made = Join-Path $Copy 'Builds\ReleaseTest'
        $aside = $made + '_aside_' + (Get-Date -Format 'MMdd_HHmm')
        $another = Test-Path -LiteralPath $made
        if ($another) { Move-Item -LiteralPath $made -Destination $aside; Say ('another build stood in the copy: it waits in ' + $aside) }
        $good = $false
        $code = 1
        $began = Get-Date
        try {
            $code = Run-Unity 'build' @('-quit', '-executeMethod', 'ChessFight.Editor.NetworkSetup.BuildRelease')
            $good = $code -eq 0 -and (Test-Path -LiteralPath (Join-Path $made 'ChessFight.exe')) -and (Test-Path -LiteralPath (Join-Path $made 'steam_appid.txt'))
            if ($good -and ((Get-Content -LiteralPath (Join-Path $made 'ChessFight_Data\boot.config') -Encoding UTF8) -match 'player-connection')) { Say 'boot.config names this PC: a development build?'; $good = $false }
            if ($good) {
                Get-ChildItem -LiteralPath $made -Directory | Where-Object { $_.Name -match 'DoNotShip|DontShip' } | Remove-Item -Recurse -Force
                $to = Join-Path $Builds ((Get-Date -Format 'MM.dd') + '-' + $Name + '-' + (Get-Date -Format 'HHmm'))
                New-Item -ItemType Directory -Force -Path $Builds | Out-Null
                Move-Item -LiteralPath $made -Destination $to
                Set-Content -LiteralPath (Join-Path $out 'build.txt') -Value $to -Encoding UTF8
                $link = (New-Object -ComObject WScript.Shell).CreateShortcut((Join-Path $to 'start_dx11.lnk'))
                $link.TargetPath = Join-Path $to 'ChessFight.exe'
                $link.Arguments = '-force-d3d11'
                $link.WorkingDirectory = $to
                $link.Save()
                $words = -join (0xC5EC, 0xAE30, 0xB85C, 0x20, 0xCF1C, 0xAE30 | ForEach-Object { [char]$_ })  # "start here", for a reader of Korean; this file stays in English letters
                Rename-Item -LiteralPath (Join-Path $to 'start_dx11.lnk') -NewName ($words + ' (DirectX 11).lnk')
                $files = @(Get-ChildItem -LiteralPath $to -Recurse -File)
                Say ('the build: ' + $to + ', ' + $files.Count + ' files, ' + [math]::Round(($files | Measure-Object Length -Sum).Sum / 1GB, 2) + ' GB, ' + [int]((Get-Date) - $began).TotalSeconds + ' s, C: ' + (Free) + ' GB free')
            } else {
                Say ('no build, exit ' + $code)
                $log = Join-Path $out 'unity_build.log'
                if (Test-Path -LiteralPath $log) { Get-Content -LiteralPath $log -Tail 40 -Encoding UTF8 }
            }
        } finally {
            if ($another) {
                if (Test-Path -LiteralPath $made) { Move-Item -LiteralPath $made -Destination ($made + '_failed_' + (Get-Date -Format 'MMdd_HHmm')) }
                Move-Item -LiteralPath $aside -Destination $made
            }
        }
        Write-Output ('exit ' + $(if ($good) { 0 } elseif ($code) { $code } else { 1 }))
    }
    'built' {
        $game = (Get-Content -LiteralPath (Join-Path $out 'build.txt') -Encoding UTF8 -TotalCount 1).Trim()
        $folder = Join-Path $out 'built'
        $film = Join-Path $(if ($Keep) { $out } else { $folder }) 'film'
        $player = Join-Path $out 'built_player'  # hard links to the build's files but steam_api64.dll: Steam shall not see a test as somebody playing
        foreach ($old in $folder, $film, $player) { if (Test-Path -LiteralPath $old) { Remove-Item -LiteralPath $old -Recurse -Force } }
        New-Item -ItemType Directory -Force -Path $folder, $film | Out-Null
        foreach ($f in Get-ChildItem -LiteralPath $game -Recurse -File) {
            if ($f.Name -eq 'steam_api64.dll') { continue }
            $to = Join-Path $player $f.FullName.Substring($game.Length + 1)
            New-Item -ItemType Directory -Force -Path (Split-Path $to -Parent) | Out-Null
            New-Item -ItemType HardLink -Path $to -Target $f.FullName | Out-Null
        }
        $list = Join-Path $folder 'moments.txt'
        $seconds = @($At -split ',' | ForEach-Object { $_.Trim() })
        $moments = @('-100 ' + $seconds[0] + ' W1') + @(for ($i = 0; $i -lt $seconds.Count; $i++) { '{0} {1} W{2}' -f $seconds[$i], $(if ($i + 1 -lt $seconds.Count) { $seconds[$i + 1] } else { 99999 }), (1 + $i % 3) })  # without a gap: BotFilm does not find its camera again once it is off
        [System.IO.File]::WriteAllLines($list, [string[]]$moments)
        $arguments = @('-force-d3d11', '-screen-fullscreen', '0', '-screen-width', '1280', '-screen-height', '720', '-botFilm', ('"' + $film + '"'), '-botFilmList', ('"' + $list + '"'), '-botMatch', 'pawnrush', '-botMatches', '1',
            '-botSeed', $Seed, '-botTeamSize', '6', '-botBrain', 'route', '-botHostBench', '300', '-botMaxMatchSeconds', '900', '-botWayPartial', '-botRecord', '0', '-noPlayRecord', '-botOnlineSize', '-botPilot', 'late_3-4', '-botFrame', '60',
            '-botOut', ('"' + $folder + '"'), '-logFile', ('"' + (Join-Path $folder 'player.log') + '"'))
        $began = Get-Date
        $p = Start-Process -FilePath (Join-Path $player 'ChessFight.exe') -ArgumentList $arguments -PassThru
        $null = $p.Handle
        $done = $p.WaitForExit(12 * 60000)
        if (-not $done) { Say 'the game did not end by itself after 12 minutes: closed'; & taskkill.exe /PID $p.Id /T /F | Out-Null; $p.WaitForExit() }
        $pictures = @(Get-ChildItem -LiteralPath $film -Filter '*.jpg')
        Say ('the build ran the wardrobe: ' + [int]((Get-Date) - $began).TotalSeconds + ' s, exit ' + $(if ($done) { $p.ExitCode } else { 'closed' }) + ', pictures: ' + $pictures.Count)
        Select-String -LiteralPath (Join-Path $folder 'player.log') -Encoding UTF8 -Pattern 'Exception|Shader|error|Missing' | ForEach-Object { $_.Line.Trim() } | Select-Object -Unique | Select-Object -First 25 | ForEach-Object { Say ('  LOG ' + $_) }
        foreach ($f in $pictures) {  # a run leaves thousands: the first and the hundred and twentieth of every moment
            if ($f.Name -match '_00(001|120)\.jpg$') { Copy-Item -LiteralPath $f.FullName -Destination (Join-Path $folder ('film_' + $f.Name)) }
            if (-not $Keep) { Remove-Item -LiteralPath $f.FullName -Force }
        }
        foreach ($f in Get-ChildItem -LiteralPath $film -File | Where-Object { $_.Extension -ne '.jpg' }) { Copy-Item -LiteralPath $f.FullName -Destination (Join-Path $folder ('film_' + $f.Name)) }
        Pack 'built'
        Remove-Item -LiteralPath $player -Recurse -Force  # the links only: the build keeps its files
        Say ('files of the build: ' + @(Get-ChildItem -LiteralPath $game -Recurse -File).Count)
        Write-Output ('exit ' + $(if ($done) { $p.ExitCode } else { 99 }))
    }
    'film' {
        $film = Join-Path $out 'film'
        if ($Cuts -eq 'none') { if (Test-Path -LiteralPath $film) { Remove-Item -LiteralPath $film -Recurse -Force }; Say 'the film is thrown away'; Write-Output 'exit 0'; return }
        $pictures = @(Get-ChildItem -LiteralPath $film -Filter '*.jpg' | Sort-Object Name)
        $some = if ($Cuts) {
            foreach ($cut in $Cuts -split ',') { $w = $cut.Trim() -split '_'; foreach ($i in [int]$w[1]..[int]$w[2]) { Get-Item -LiteralPath (Join-Path $film ('{0}_{1:00000}.jpg' -f $w[0], $i)) -ErrorAction SilentlyContinue } }
        } else { for ($i = 0; $i -lt $pictures.Count; $i += 15) { $pictures[$i] } }
        $to = Join-Path $out $(if ($Cuts) { 'cuts.zip' } else { 'film.zip' })
        if (Test-Path -LiteralPath $to) { Remove-Item -LiteralPath $to -Force }
        Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
        $z = [System.IO.Compression.ZipFile]::Open($to, 'Create')
        try { foreach ($f in @($some)) { $null = [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($z, $f.FullName, $f.Name, 'NoCompression') } } finally { $z.Dispose() }
        Say ('packed ' + (Split-Path $to -Leaf) + ': ' + @($some).Count + ' of ' + $pictures.Count + ' pictures, ' + [math]::Round((Get-Item -LiteralPath $to).Length / 1MB, 1) + ' MB')
        Write-Output 'exit 0'
    }
    'store' {
        if (-not (Test-Path -LiteralPath $ticket)) { throw 'The copy has not been taken (-Run take).' }
        $env:GIT_TERMINAL_PROMPT = '0'  # without the PC's own sign-in it fails; no window asks for one
        $env:GCM_INTERACTIVE = 'never'
        $files = @(foreach ($top in $ours) {
            $dir = In-Copy $top
            if (Test-Path -LiteralPath $dir -PathType Container) { Get-ChildItem -LiteralPath $dir -Recurse -File | Where-Object { $_.Extension -in '.fbx', '.png', '.wav', '.bytes' } }
        })
        $names = @($files | ForEach-Object { $_.FullName.Substring($Copy.Length + 1) -replace '\\', '/' })
        $plain = @(Git-Copy (@('check-attr', 'filter', '--') + $names) | Where-Object { $_ -notmatch ': filter: lfs$' })
        if ($plain.Count -gt 0) { throw ('not for the store, says .gitattributes: ' + (($plain | Select-Object -First 5) -join ', ')) }
        $sums = @(for ($i = 0; $i -lt $files.Count; $i++) { [pscustomobject]@{ sum = (Hash $files[$i].FullName).ToLower(); size = $files[$i].Length; name = $names[$i] } })
        # git's own filter lays each file into the clone's store, from where it is sent
        for ($i = 0; $i -lt $names.Count; $i += 40) { Git-Copy (@('hash-object', '-w', '--') + $names[$i..([math]::Min($i + 39, $names.Count - 1))]) | Out-Null }
        $all = @($sums | ForEach-Object { $_.sum } | Select-Object -Unique)
        for ($i = 0; $i -lt $all.Count; $i += 40) { Say ('sent: ' + (@(Git-Copy (@('lfs', 'push', '--object-id', 'origin') + $all[$i..([math]::Min($i + 39, $all.Count - 1))])) | Select-Object -Last 1)) }
        [System.IO.File]::WriteAllLines((Join-Path $out 'store.txt'), [string[]]@($sums | ForEach-Object { $_.sum + ' ' + $_.size + ' ' + $_.name }))
        Say ('in the store: ' + $all.Count + ' files, ' + [math]::Round(($files | Measure-Object Length -Sum).Sum / 1MB, 1) + ' MB')
        Write-Output 'exit 0'
    }
    'shader' {
        $texts = Join-Path $out $Name
        if (Test-Path -LiteralPath $texts) { Remove-Item -LiteralPath $texts -Recurse -Force }
        Expand-Archive -LiteralPath (Join-Path $out ($Name + '.zip')) -DestinationPath $texts
        foreach ($line in & (Join-Path $here 'shader_time.ps1') -Folder $texts -Out (Join-Path $out ($Name + '.txt')) -Minutes $Minutes) { Say ('  ' + $line) }
        Write-Output 'exit 0'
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
