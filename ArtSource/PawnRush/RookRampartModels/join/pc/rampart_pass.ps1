# R1153 (rook rampart): borrows the shared Unity copy for a commit of the work branch, lays that pass's new models and pictures over it, runs one Unity
# job there, and gives the copy back exactly as it was found (its branch, its commit and its changed files, all checked by their hashes).
#   powershell -NoProfile -ExecutionPolicy Bypass -File rampart_pass.ps1 -Run take|put|open|shots|walk|film|check|play|clip|bots|court|cost|look|build|built|jpg|state|back -Pass 7 [-Commit <sha>]
# take: write down and keep what the copy holds, then stand it on the commit; once more with another commit later on
# put: unpack pass<N>_*.zip of this folder (rampart_make.ps1's models, the pictures and sounds from the cloud); open: let Unity compile and import
# shots, walk (what a runner sees along the way), look: pictures; film: each device filmed with the game's sound, in zips small enough to send;
# check, play: the course's two checks; clip: where the follow camera sees into a model, without and with its own walls (CameraShells), every -Cell metres,
# and how much nearer they bring it (-Whole: a third run with whole models as walls, to compare; -Others: other maps as well, when the camera's shared code
# has changed);
# bots: twelve bots run the course in the match's own scene, one of them (-Who) filmed through the game's own camera and with its sound, in zips;
# court: the citadel's ward at the course's end with the mini-games in it (R1178, what Tools/Run-SectionCourts.ps1 does): its checks and pictures, for
# every early mini-game or those of -Only (A,C);
# cost: how long one picture of the game takes at four places of this course and of the others (-Maps), all in one run on the same PC;
# build: the game itself (a release build) with this commit, and with another branch's work for the time of the build (-With branch@commit), moved to
# -Builds as <day>-<Name>-<time>; built: that game, without its Steam file, photographs a bot's way through the rampart (what the Editor draws, a build
# can still lose: a shader's variants, a material only the code names);
# jpg: the pictures small enough to send
param(
    [Parameter(Mandatory = $true)][ValidateSet('take', 'put', 'open', 'shots', 'walk', 'film', 'check', 'play', 'clip', 'bots', 'court', 'cost', 'look', 'build', 'built', 'jpg', 'state', 'back')][string]$Run,
    [string]$Pass = '7',
    [string]$Commit = '',
    [string]$Only = '',
    [int]$Minutes = 14,
    [string]$Cell = '1',
    [switch]$Whole,
    [string]$Others = '',  # KnightStables,FlagDrillYard,RoyalKitchen,RoyalClockTower,PortraitGallery
    [string]$OtherCell = '2',  # those are only looked at for what the shared code does: a quarter of the places will do
    [string]$Who = 'W1',
    [string]$Level = 'good',
    [string]$Seed = '5001',
    [string]$With = '',  # claude/project-thread-b6dmj6@9a0655440
    [string]$Name = 'rampart',
    [string]$Builds = 'C:\Users\trews\OneDrive\Desktop\chess5555\Builds',
    [string]$Case = '',  # built: a run of its own beside the others (built_<Case>)
    [string]$More = '',  # built: words added to the game's command line ('-force-gfx-mt')
    [string]$At = '3,10,16,24,32,40,50,60,70,80,90,100,110,120,135,150',  # built: the seconds of the race when another bot is looked at
    [string]$Maps = 'Early_1-5_RookRampart,Early_1-1_RoyalWaterGarden,Early_1-2_RoyalCarriageYard,Early_1-3_FlagDrillYard,Early_1-4_KnightStables,Mid_2-1_GrandStairHall,Mid_2-2_RoyalClockTower,Mid_2-5_RoyalKitchen,Early_1-5_RookRampart',  # the rampart first and last: the first course also pays for the start
    [string]$Root = 'C:\Users\trews\OneDrive\Desktop\chess5555\ChessFight',
    [string]$Copy = 'C:\cf-pr5\ChessFight'
)
$ErrorActionPreference = 'Stop'
try { [Console]::OutputEncoding = [System.Text.Encoding]::UTF8 } catch { }  # without a console there is nothing to set
$here = Join-Path $Root 'Logs\rampart_unity'
$out = Join-Path $here ('out\pass' + $Pass)
$kept = Join-Path $here 'kept'
$ticket = Join-Path $kept 'ticket.json'
$branch = 'claude/project-thread-kmc770'
$ours = @('Assets/Resources/RookRampart', 'Assets/Art/RookRampart', 'Assets/Resources/RookRampartSfx', 'Assets/Resources/RookRampartSfx.meta')  # in this copy nothing but the rampart's own files is there
$own = '^(Assets/Resources/RookRampart(Sfx)?(\.meta$|/)|Assets/Art/RookRampart(\.meta$|/))'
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
function Run-Unity([string]$name, [string[]]$more) {
    Nobody-There
    if (-not (Test-Path -LiteralPath $ticket)) { throw 'The copy has not been taken (-Run take).' }
    if ((Free) -lt 3.5) { throw ('Only ' + (Free) + ' GB free on C:') }
    $exe = @('C:\Program Files\Unity\Hub\Editor\6000.3.11f1\Editor\Unity.exe', 'D:\Unity\Hub\Editor\6000.3.11f1\Editor\Unity.exe', 'D:\Unity\6000.3.11f1\Editor\Unity.exe') | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    if (-not $exe) { throw 'Unity 6000.3.11f1 was not found.' }
    $log = Join-Path $out ('unity_' + $name + '.log')
    $arguments = @('-batchmode', '-projectPath', ('"' + $Copy + '"'), '-logFile', ('"' + $log + '"')) + $more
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
    # What went wrong, if anything, and what the rampart's own scripts said (their lines begin with the map's Korean name).
    $bad = Select-String -LiteralPath $log -Encoding UTF8 -Pattern 'error CS\d+|^(\w+)?Exception:|Shader error|Failed to import|\[RookRampartShots\] (gave up|NO |UNPAINTED)|\[\uB8E9 \uC131\uBCBD\uAE38' | ForEach-Object { $_.Line.Trim() } | Select-Object -Unique | Select-Object -First 40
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
# One run of the map's own picture tool; its pictures and what it wrote go to the folder <name> of this pass.
function Photograph([string]$name, [string[]]$more) {
    if ($Only) { $more += @('-rrShots', $Only) }
    $folder = Join-Path $Copy 'Logs\RookRampartShots'
    if (Test-Path -LiteralPath $folder) { Get-ChildItem -LiteralPath $folder -File | Remove-Item -Force }
    $code = Run-Unity $name (@('-executeMethod', 'ChessFight.PawnRush.Editor.RookRampartPlayShots.RunBatch', '-rrTime', '40') + $more)
    Take 'Logs\RookRampartShots' (Join-Path $out $name)
    $report = Join-Path $out ($name + '\shots.txt')
    if (Test-Path -LiteralPath $report) { Get-Content -LiteralPath $report -Encoding UTF8 } else { Say 'no shots.txt'; Get-Content -LiteralPath (Join-Path $out ('unity_' + $name + '.log')) -Tail 30 -Encoding UTF8 }
    Write-Output ('exit ' + $code)
}

# The films of a folder in zips <name>_1.zip ... of at most 28 MB (a film is not packed any smaller), with what was written beside them.
function Pack-Films([string]$from, [string]$name) {
    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    Get-ChildItem -LiteralPath $out -Filter ($name + '_*.zip') | Remove-Item -Force
    $n = 0
    $size = 0
    $zip = $null
    foreach ($p in @(Get-ChildItem -LiteralPath $from -File -ErrorAction SilentlyContinue | Where-Object { $_.Extension -in '.mp4', '.csv', '.txt', '.json', '.gz' } | Sort-Object Name)) {
        if ($zip -and ($size + $p.Length) -gt 28MB) { $zip.Dispose(); $zip = $null }
        if (-not $zip) { $n++; $size = 0; $zip = [System.IO.Compression.ZipFile]::Open((Join-Path $out ($name + '_' + $n + '.zip')), [System.IO.Compression.ZipArchiveMode]::Create) }
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $p.FullName, $p.Name, [System.IO.Compression.CompressionLevel]::NoCompression) | Out-Null
        $size += $p.Length
    }
    if ($zip) { $zip.Dispose() }
    Get-ChildItem -LiteralPath $out -Filter ($name + '_*.zip') | ForEach-Object { Say ($_.Name + ' ' + [math]::Round($_.Length / 1MB, 1) + ' MB') }
}

switch ($Run) {
    'state' {
        Say ('copy at ' + (Git-Copy @('rev-parse', '--short', 'HEAD')) + ', taken: ' + (Test-Path -LiteralPath $ticket) + ', C: ' + (Free) + ' GB free, Unity open on it: ' + @(Unity-On-Copy).Count)
        Dirty | Select-Object -First 20
    }
    'take' {
        Nobody-There
        if (-not $Commit) { throw 'Which commit? (-Commit)' }
        if ((Free) -lt 4.5) { throw ('Only ' + (Free) + ' GB free on C:') }
        if (-not (Test-Path -LiteralPath $ticket)) {
            if (Test-Path -LiteralPath $kept) { throw ($kept + ' is there without a ticket: look at it first') }
            New-Item -ItemType Directory -Force -Path $kept | Out-Null
            $was = @(Git-Copy @('branch', '--show-current')) -join ''
            $files = @()
            foreach ($line in Dirty) {
                $state = $line.Substring(0, 2)
                $name = $line.Substring(3)
                if ($state -ne ' M' -and $state -ne '??') { throw ('a change of a kind this script does not keep: ' + $line) }
                $to = In-Kept $name
                New-Item -ItemType Directory -Force -Path (Split-Path $to -Parent) | Out-Null
                Copy-Item -LiteralPath (In-Copy $name) -Destination $to
                $hash = Hash (In-Copy $name)
                if ((Hash $to) -ne $hash) { throw ($name + ' was not kept whole') }
                $files += [pscustomobject]@{ state = $state; name = $name; hash = $hash }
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
        Git-Copy (@('clean', '-fdq', '--') + $ours) | Out-Null
        $left = Dirty
        Say ('the copy stands on ' + (Git-Copy @('rev-parse', '--short', 'HEAD')) + ', changed files: ' + $left.Count + ', C: ' + (Free) + ' GB free')
        $left | Select-Object -First 20
        $pointers = @(Get-ChildItem -LiteralPath (In-Copy $ours[0]) -Recurse -File -Filter '*.fbx' | Where-Object { $_.Length -lt 200 })
        if ($pointers.Count -gt 0) { throw ('models that are only LFS pointers: ' + $pointers.Count) }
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
        Say ('files put in: ' + @($names | Sort-Object -Unique).Count + ', other than the commit: ' + @(Dirty).Count + ', C: ' + (Free) + ' GB free')
    }
    'open' { Write-Output ('exit ' + (Run-Unity 'open' @('-quit'))) }
    'shots' { Photograph 'shots' @() }
    'walk' { Photograph 'walk' @('-rrWalk') }
    'film' {
        Photograph 'film' @('-rrFilm')
        Pack-Films (Join-Path $out 'film') 'film'
    }
    'check' {
        $code = Run-Unity 'check' @('-executeMethod', 'ChessFight.PawnRush.Editor.RookRampartValidation.RunBatch')
        Take 'Logs\RookRampartValidation' (Join-Path $out 'validation')
        $report = Join-Path $out 'validation\rampart.txt'
        if (Test-Path -LiteralPath $report) { Get-Content -LiteralPath $report -Encoding UTF8 | Where-Object { $_ -match 'FAIL|PASS|checks|failed' } | Select-Object -Last 60 }
        Write-Output ('exit ' + $code)
    }
    'play' {
        $code = Run-Unity 'play' @('-executeMethod', 'ChessFight.PawnRush.Editor.RookRampartPlayCheck.RunPlayBatch')
        Take 'Logs\RookRampartValidation' (Join-Path $out 'validation')
        $report = Join-Path $out 'validation\play.txt'
        if (Test-Path -LiteralPath $report) { Get-Content -LiteralPath $report -Encoding UTF8 }
        Write-Output ('exit ' + $code)
    }
    'clip' {
        $Minutes = [math]::Max($Minutes, 28)  # the tool itself gives up after 25
        $folder = Join-Path $Copy 'Logs\CameraClip'
        if (Test-Path -LiteralPath $folder) { Get-ChildItem -LiteralPath $folder -File -Filter 'RookRampart*' | Remove-Item -Force }
        $job = @('-executeMethod', 'ChessFight.PawnRush.Editor.PawnRushCameraClip.RunBatch', '-ccMaps', 'RookRampart', '-ccPictures', '12', '-ccCell', $Cell)
        $codes = @(Run-Unity 'clip_before' ($job + '-ccNoBlockers'))
        $codes += Run-Unity 'clip_after' ($job + '-ccPull')
        if ($Whole) { $codes += Run-Unity 'clip_whole' ($job + @('-ccWhole', '-ccPull')) }
        $to = Join-Path $out 'clip'
        New-Item -ItemType Directory -Force -Path $to | Out-Null
        if ($Others) {
            $began = Get-Date
            $codes += Run-Unity 'clip_others' @('-executeMethod', 'ChessFight.PawnRush.Editor.PawnRushCameraClip.RunBatch', '-ccMaps', $Others, '-ccPictures', '0', '-ccCell', $OtherCell, '-ccPull')
            Get-ChildItem -LiteralPath $folder -File | Where-Object { $_.LastWriteTime -gt $began } | Copy-Item -Destination $to -Force
            foreach ($map in $Others -split ',') {
                $report = Join-Path $to ($map + '_pull.txt')
                if (Test-Path -LiteralPath $report) { Get-Content -LiteralPath $report -Encoding UTF8 -TotalCount 1 } else { Say ('no ' + $map + '_pull.txt') }
            }
        }
        if (Test-Path -LiteralPath $folder) { Get-ChildItem -LiteralPath $folder -File -Filter 'RookRampart*' | Copy-Item -Destination $to -Force }
        foreach ($name in 'RookRampart_noblock.txt', 'RookRampart.txt', 'RookRampart_pull.txt', 'RookRampart_whole.txt', 'RookRampart_whole_pull.txt') {
            $report = Join-Path $to $name
            if (Test-Path -LiteralPath $report) { Get-Content -LiteralPath $report -Encoding UTF8 -TotalCount 40 } elseif ($Whole -or $name -notmatch 'whole') { Say ('no ' + $name) }
        }
        Write-Output ('exit ' + ($codes -join ' and '))
    }
    'bots' {
        $Minutes = [math]::Max($Minutes, 28)  # the tool itself gives up after 25
        $folder = Join-Path $out ('bots_' + $Who)
        New-Item -ItemType Directory -Force -Path $folder | Out-Null
        Get-ChildItem -LiteralPath $folder -File | Remove-Item -Force
        $code = Run-Unity 'bots' @('-executeMethod', 'ChessFight.PawnRush.Editor.BotRunFilm.RunBatch', '-botMatch', 'pawnrush', '-botMatches', '1', '-botSeed', $Seed, '-botPilot', 'early_1-5', '-botHostBench', '300',
            '-botMaxMatchSeconds', '900', '-botBrain', 'route', '-botPersonas', $Level, '-botTeamSize', '6', '-botWayPartial', '-botFrame', '60', '-botRecord', '0', '-noPlayRecord', '-botSound', '-botOnlineSize', '-botHostBenchTrace',
            '-brWho', $Who, '-botOut', ('"' + $folder + '"'))
        $report = Join-Path $folder 'run.txt'
        if (Test-Path -LiteralPath $report) { Get-Content -LiteralPath $report -Encoding UTF8 } else { Say 'no run.txt'; Get-Content -LiteralPath (Join-Path $out 'unity_bots.log') -Tail 40 -Encoding UTF8 }
        Pack-Films $folder ('bots_' + $Who)
        Write-Output ('exit ' + $code)
    }
    'court' {
        $Minutes = [math]::Max($Minutes, 42)  # the tool itself gives up after 40
        $folder = Join-Path $Copy 'Logs\SectionCourts'
        $aside = $folder + '_aside'
        $to = Join-Path $out 'court'
        if (Test-Path -LiteralPath $aside) { throw ($aside + ' is there: look at it first') }
        if (Test-Path -LiteralPath $folder) { Move-Item -LiteralPath $folder -Destination $aside }  # another thread's pictures: the tool begins by deleting
        try {
            $job = @('-executeMethod', 'ChessFight.PawnRush.Editor.SectionCourtCheck.RunBatch', '-courtSections', '1-5')
            if ($Only) { $job += @('-courtGames', $Only) }
            $code = Run-Unity 'court' $job
            Take 'Logs\SectionCourts' $to
        } finally {
            if (Test-Path -LiteralPath $folder) { Remove-Item -LiteralPath $folder -Recurse -Force }
            if (Test-Path -LiteralPath $aside) { Move-Item -LiteralPath $aside -Destination $folder }
        }
        $report = Join-Path $to 'report.txt'
        if (Test-Path -LiteralPath $report) { Get-Content -LiteralPath $report -Encoding UTF8 } else { Say 'no report.txt'; Get-Content -LiteralPath (Join-Path $out 'unity_court.log') -Tail 40 -Encoding UTF8 }
        Write-Output ('exit ' + $code)
    }
    'cost' {
        $folder = Join-Path $out 'cost'
        New-Item -ItemType Directory -Force -Path $folder | Out-Null
        $code = Run-Unity 'cost' @('-executeMethod', 'ChessFight.PawnRush.Editor.GfxShots.Run', '-gfxOut', ('"' + $folder + '"'), '-gfxTag', 'cost', '-gfxSections', $Maps, '-gfxSpots', '1,2,3,0wide', '-gfxTime', '60', '-gfxWidth', '3840', '-gfxHeight', '2160')  # large, or a light map leaves the card half asleep
        $report = Join-Path $folder 'times_cost.csv'
        if (Test-Path -LiteralPath $report) { Get-Content -LiteralPath $report -Encoding UTF8 } else { Say 'no times_cost.csv' }
        Write-Output ('exit ' + $code)
    }
    'look' {
        $folder = Join-Path $out 'look'
        New-Item -ItemType Directory -Force -Path $folder | Out-Null
        $code = Run-Unity 'look' @('-executeMethod', 'ChessFight.PawnRush.Editor.GfxShots.Run', '-gfxOut', ('"' + $folder + '"'), '-gfxTag', ('pass' + $Pass), '-gfxSections', 'Early_1-5_RookRampart')
        Get-ChildItem -LiteralPath $folder -Filter 'notes_*.txt' | ForEach-Object { Get-Content -LiteralPath $_.FullName -Encoding UTF8 | Select-Object -Last 25 }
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
        $mixed = $false
        $good = $false
        $code = 1
        $began = Get-Date
        try {
            if ($With) {
                $branchOf, $commitOf = $With -split '@'
                Git-Copy @('fetch', 'origin', $branchOf) | Out-Null
                Git-Copy @('merge-base', '--is-ancestor', $commitOf, 'FETCH_HEAD') | Out-Null
                $mixed = $true
                try { Git-Copy @('-c', 'user.name=Claude', '-c', 'user.email=noreply@anthropic.com', 'merge', '--no-ff', '--no-commit', $commitOf) | Out-Null } catch { Say 'the merge stopped at some files' }
                $open = @(Git-Copy @('diff', '--name-only', '--diff-filter=U'))
                $clash = @($open | Where-Object { $_ -match '^(Assets|Packages|ProjectSettings)/' })
                if ($clash.Count -gt 0) { throw ('these do not go together: ' + ($clash -join ', ')) }
                if (-not (Test-Path -LiteralPath (@(Git-Copy @('rev-parse', '--path-format=absolute', '--git-path', 'MERGE_HEAD')) -join ''))) { throw ('nothing of ' + $With + ' came in') }
                Say ('with ' + $With + ': ' + @(Git-Copy @('diff', '--cached', '--name-only', 'HEAD', '--', 'Assets')).Count + ' files, left open (documents only): ' + $open.Count)
            }
            $code = Run-Unity 'build' @('-quit', '-executeMethod', 'ChessFight.Editor.NetworkSetup.BuildRelease')
            $good = $code -eq 0 -and (Test-Path -LiteralPath (Join-Path $made 'ChessFight.exe')) -and (Test-Path -LiteralPath (Join-Path $made 'steam_appid.txt'))
            if ($good -and ((Get-Content -LiteralPath (Join-Path $made 'ChessFight_Data\boot.config') -Encoding UTF8) -match 'player-connection')) { Say 'boot.config names this PC: a development build?'; $good = $false }
            if ($good) {
                Get-ChildItem -LiteralPath $made -Directory | Where-Object { $_.Name -match 'DoNotShip|DontShip' } | Remove-Item -Recurse -Force
                $to = Join-Path $Builds ((Get-Date -Format 'MM.dd') + '-' + $Name + '-' + (Get-Date -Format 'HHmm'))
                New-Item -ItemType Directory -Force -Path $Builds | Out-Null
                Move-Item -LiteralPath $made -Destination $to
                Set-Content -LiteralPath (Join-Path $out 'build.txt') -Value $to -Encoding UTF8
                $files = @(Get-ChildItem -LiteralPath $to -Recurse -File)
                Say ('the build: ' + $to + ', ' + $files.Count + ' files, ' + [math]::Round(($files | Measure-Object Length -Sum).Sum / 1GB, 2) + ' GB, ' + [int]((Get-Date) - $began).TotalSeconds + ' s, C: ' + (Free) + ' GB free')
            } else {
                Say ('no build, exit ' + $code)
                $log = Join-Path $out 'unity_build.log'
                if (Test-Path -LiteralPath $log) { Get-Content -LiteralPath $log -Tail 40 -Encoding UTF8 }
            }
        } finally {
            if ($mixed) {
                try { Git-Copy @('merge', '--abort') | Out-Null } catch { Say ('merge --abort: ' + $_); Git-Copy @('reset', '--hard', 'HEAD') | Out-Null }
                Say ('the other branch is out again, changed files: ' + @(Dirty).Count)
            }
            if ($another) {
                if (Test-Path -LiteralPath $made) { Move-Item -LiteralPath $made -Destination ($made + '_failed_' + (Get-Date -Format 'MMdd_HHmm')) }
                Move-Item -LiteralPath $aside -Destination $made
            }
        }
        Write-Output ('exit ' + $code)
    }
    'built' {
        $game = (Get-Content -LiteralPath (Join-Path $out 'build.txt') -Encoding UTF8 -TotalCount 1).Trim()
        $folder = Join-Path $out ('built' + $(if ($Case) { '_' + $Case }))
        $player = Join-Path $out 'built_player'  # hard links to the build's files but steam_api64.dll: Steam shall not see a test as dy playing
        foreach ($old in $folder, $player) { if (Test-Path -LiteralPath $old) { Remove-Item -LiteralPath $old -Recurse -Force } }
        New-Item -ItemType Directory -Force -Path (Join-Path $folder 'film') | Out-Null
        foreach ($f in Get-ChildItem -LiteralPath $game -Recurse -File) {
            if ($f.Name -eq 'steam_api64.dll') { continue }
            $to = Join-Path $player $f.FullName.Substring($game.Length + 1)
            New-Item -ItemType Directory -Force -Path (Split-Path $to -Parent) | Out-Null
            New-Item -ItemType HardLink -Path $to -Target $f.FullName | Out-Null
        }
        $list = Join-Path $folder 'moments.txt'
        $cuts = @($At -split ',' | ForEach-Object { $_.Trim() })
        $moments = @('-100 ' + $cuts[0] + ' W1') + @(for ($i = 0; $i -lt $cuts.Count; $i++) { '{0} {1} W{2}' -f $cuts[$i], $(if ($i + 1 -lt $cuts.Count) { $cuts[$i + 1] } else { 99999 }), (1 + $i % 3) })  # without a gap: BotFilm does not find its camera again once it is off (Camera.main)
        [System.IO.File]::WriteAllLines($list, [string[]]$moments)
        $arguments = @('-screen-fullscreen', '0', '-screen-width', '1280', '-screen-height', '720', '-botFilm', ('"' + (Join-Path $folder 'film') + '"'), '-botFilmList', ('"' + $list + '"'), '-botMatch', 'pawnrush', '-botMatches', '1',
            '-botSeed', $Seed, '-botTeamSize', '6', '-botBrain', 'route', '-botHostBench', '300', '-botMaxMatchSeconds', '900', '-botWayPartial', '-botRecord', '0', '-noPlayRecord', '-botOnlineSize', '-botPilot', 'early_1-5', '-botFrame', '60',
            '-botOut', ('"' + $folder + '"'), '-logFile', ('"' + (Join-Path $folder 'player.log') + '"')) + @($More -split ' ' | Where-Object { $_ })
        $began = Get-Date
        $p = Start-Process -FilePath (Join-Path $player 'ChessFight.exe') -ArgumentList $arguments -PassThru
        $null = $p.Handle
        $done = $p.WaitForExit(12 * 60000)
        if (-not $done) { Say 'the game did not end by itself after 12 minutes: closed'; & taskkill.exe /PID $p.Id /T /F | Out-Null; $p.WaitForExit() }
        $pictures = @(Get-ChildItem -LiteralPath (Join-Path $folder 'film') -Filter '*.jpg')
        Say ('the build ran the rampart: ' + [int]((Get-Date) - $began).TotalSeconds + ' s, exit ' + $(if ($done) { $p.ExitCode } else { 'closed' }) + ', pictures: ' + $pictures.Count)
        Select-String -LiteralPath (Join-Path $folder 'player.log') -Encoding UTF8 -Pattern 'Exception|Shader|error|Missing' | ForEach-Object { $_.Line.Trim() } | Select-Object -Unique | Select-Object -First 25 | ForEach-Object { Say ('  LOG ' + $_) }
        $bench = Join-Path $folder 'bench.json'
        if (-not (Test-Path -LiteralPath $bench)) { Say 'no bench.json' }
        $send = $folder + '.zip'
        if (Test-Path -LiteralPath $send) { Remove-Item -LiteralPath $send -Force }
        Add-Type -AssemblyName System.IO.Compression
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $zip = [System.IO.Compression.ZipFile]::Open($send, [System.IO.Compression.ZipArchiveMode]::Create)
        try {
            foreach ($f in @($pictures | Where-Object { $_.Name -match '_00(001|120)\.jpg$' }) + @(Get-ChildItem -LiteralPath $folder -File | Where-Object { $_.Extension -in '.txt', '.json', '.log' }) + @(Get-ChildItem -LiteralPath (Join-Path $folder 'film') -Filter '*.txt')) {
                [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $f.FullName, $(if ($f.DirectoryName -eq $folder) { $f.Name } else { 'film_' + $f.Name })) | Out-Null
            }
        } finally { $zip.Dispose() }
        Remove-Item -LiteralPath $player -Recurse -Force  # the links only: the build keeps its files
        foreach ($p in $pictures) { if ($p.Name -notmatch '_00(001|120)\.jpg$') { Remove-Item -LiteralPath $p.FullName -Force } }  # a run leaves thousands
        Say ((Split-Path $send -Leaf) + ' ' + [math]::Round((Get-Item -LiteralPath $send).Length / 1MB, 1) + ' MB, files of the build: ' + @(Get-ChildItem -LiteralPath $game -Recurse -File).Count)
    }
    'jpg' {
        $to = Join-Path $out 'jpg'
        New-Item -ItemType Directory -Force -Path $to | Out-Null
        Add-Type -AssemblyName System.Drawing
        $jpg = [System.Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object { $_.MimeType -eq 'image/jpeg' }
        $quality = New-Object System.Drawing.Imaging.EncoderParameters 1
        $quality.Param[0] = New-Object System.Drawing.Imaging.EncoderParameter ([System.Drawing.Imaging.Encoder]::Quality, [long]90)
        $n = 0
        foreach ($folder in 'shots', 'walk', 'look', 'clip') {
            $from = Join-Path $out $folder
            if (-not (Test-Path -LiteralPath $from)) { continue }
            foreach ($p in Get-ChildItem -LiteralPath $from -Filter '*.png') {
                $image = [System.Drawing.Image]::FromFile($p.FullName)
                try { $image.Save((Join-Path $to ($p.BaseName + '.jpg')), $jpg, $quality); $n++ } finally { $image.Dispose() }
            }
        }
        $court = Join-Path $out 'court'  # these are jpg already
        if (Test-Path -LiteralPath $court) { foreach ($p in Get-ChildItem -LiteralPath $court -Filter '*.jpg') { Copy-Item -LiteralPath $p.FullName -Destination (Join-Path $to ('court_' + $p.Name)) -Force; $n++ } }
        Say ('pictures as jpg: ' + $n + ' in ' + $to)
    }
    'back' {
        Nobody-There
        if (-not (Test-Path -LiteralPath $ticket)) { throw 'There is no ticket: the copy was not taken by this script.' }
        $note = Get-Content -LiteralPath $ticket -Raw -Encoding UTF8 | ConvertFrom-Json
        Git-Copy (@('clean', '-fdq', '--') + $ours) | Out-Null
        if ($note.branch) { Git-Copy @('checkout', '--force', $note.branch) | Select-Object -Last 1 } else { Git-Copy @('checkout', '--force', '--detach', $note.head) | Select-Object -Last 1 }
        foreach ($top in $ours) {  # git leaves folders that are empty but for what it does not know
            $dir = In-Copy $top
            if ((Test-Path -LiteralPath $dir) -and @(Get-ChildItem -LiteralPath $dir -Recurse -File).Count -eq 0) { Remove-Item -LiteralPath $dir -Recurse -Force }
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
