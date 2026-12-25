# The corrected bodies looked at in Unity on a borrowed copy of the project: films before and after with the same script, bakes, and puts
# the copy back the way it was found. Nothing is committed in the copy; the results lie outside of it.
#   powershell -NoProfile -ExecutionPolicy Bypass -File unity_check.ps1 -Run <what> [-Copy <folder>] [-Out <folder>]
#     state    what the copy is on, what is free, whether a Unity is open on it, which Python has numpy
#     old      only the film tool goes in: the bodies as they are       then: film -Tag old
#     measure  this branch's code goes in on the bodies as they are: writes Resources/SwordBodies.asset, what Sword Fight goes by. For
#              the one time that it is not on the branch yet, and only before "new"
#     new      this branch's code goes in, make.py corrects the FBX files, Unity bakes them, and says how far the bodies are now
#              from what Sword Fight goes by       then: film -Tag new
#     film     CharacterSkinFilm.RunBatch into <Out>\<Tag>; with -Only near just the pictures from close by
#     emotes   the emote checks' pictures of the pieces named into <Out>\<Tag>\emotes_<piece>
#     sword    Sword Fight's own checks, the hit's numbers and every piece's charged cut, into <Out>\<Tag>\sword_feel and sword_charge
#     lobby    the lobby's pictures that show the pieces into <Out>\<Tag>\lobby
#     keep     every file that is not as in the copy's commit into <Out>\files, with a list
#     instead  after "keep": the rook's eyes and the bishops that the user may still take (instead.py), baked one after the other and
#              pictured from close by into <Out>\instead_1 and instead_2. The last one stays in the copy: "back" comes next
#     commit   those of these files that make.py and the bake made, as one commit on top of this branch, made in -Repo (a clone that
#              may push: the borrowed copy may not) and pushed to -Branch; Git LFS uploads the FBX files with it. Neither the files nor
#              the index of -Repo change
#     back     the copy as it was found
param(
    [Parameter(Mandatory = $true)][ValidateSet('state', 'old', 'measure', 'new', 'film', 'emotes', 'sword', 'lobby', 'keep', 'instead', 'commit', 'back')][string]$Run,
    [string]$Copy = 'C:\cf-aitxma\unity',
    [string]$Out = 'C:\cf-aitxma\skin_out',
    [string]$Source = 'claude/project-thread-0zmpva',
    [string]$Base = '',                      # main as this branch has it: what differs from it goes in. Found by itself
    [string]$Tag = 'new',
    [string]$Pieces = 'Pawn,Rook,Knight,Bishop,Queen,King',
    [string]$Only = '',
    [string]$Branch = '',
    [string]$Repo = '',
    [string]$Python = 'python',
    [double]$KeepFree = 4.0,                 # GB of C: that stay free: Unity is ended when it gets there, and not started close to it
    [int]$Minutes = 45
)
$ErrorActionPreference = 'Stop'
try { [Console]::OutputEncoding = [System.Text.Encoding]::UTF8 } catch { }
New-Item -ItemType Directory -Force -Path $Out | Out-Null
$found = Join-Path $Out 'found.txt'
$put = Join-Path $Out 'put.txt'          # every file this script wrote into the copy
$film = '^Assets/Scripts/RagdollLabEditor/CharacterSkinFilm\.cs(\.meta)?$'
$sword = 'Assets/Resources/SwordBodies.asset'
# What make.py and the bake write. Unity writes other files of its own when it plays (Resources/Loading/PawnRushCourse.txt): those stay out.
$made = '^Assets/(Art/(PawnGenerated|PawnRushRig|Pieces)/|Resources/((Emotes|MenuPieces|PieceModels)/|SwordBodies\.asset))'

function Free { [math]::Round((Get-PSDrive C).Free / 1GB, 2) }
function Say([string]$t) { $line = (Get-Date -Format 'HH:mm:ss') + ' ' + $t; Write-Host $line; Add-Content -LiteralPath (Join-Path $Out 'check.txt') -Value $line -Encoding UTF8 }
function On-Copy { @(Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" -ErrorAction SilentlyContinue | Where-Object { $_.CommandLine -and $_.CommandLine.Contains($Copy) }) }
function Guard { if (@(On-Copy).Count -gt 0) { throw 'A Unity is open on the copy.' }; if ((Free) -lt ($KeepFree + .2)) { throw ('Only ' + (Free) + ' GB free on C:') } }
function Git-Copy { $ErrorActionPreference = 'Continue'; & git -C $Copy -c gc.auto=0 -c maintenance.auto=false -c core.quotepath=false @args; if ($LASTEXITCODE -ne 0) { throw ('git ' + ($args -join ' ') + ' failed') } }
function Status { @(Git-Copy status --porcelain --untracked-files=all | ForEach-Object { [string]$_ }) }
function In-Copy([string]$file) { Join-Path $Copy ($file -replace '/', '\') }

# The files of this branch that go in: what it changed on main under Assets and Tools, or those of them that $only fits. The copy may
# be on another branch, so each of them has to be there as it was on main, or not at all.
function Put-In([string]$only = '.') {
    Git-Copy fetch --quiet --no-auto-maintenance origin main
    $main = (Git-Copy rev-parse FETCH_HEAD).Trim()
    Git-Copy fetch --quiet --no-auto-maintenance origin $Source
    $top = (Git-Copy rev-parse FETCH_HEAD).Trim()
    $from = $Base; if (-not $from) { $from = (Git-Copy merge-base $main $top).Trim() }
    $files = @(Git-Copy diff --name-only $from $top '--' Assets Tools | Where-Object { $_ -match $only })
    $other = @(Git-Copy diff --name-only $from HEAD '--' @files)
    if ($other.Count -gt 0) { throw ('changed on the copy''s branch too: ' + ($other -join ', ')) }
    $mine = @(if (Test-Path -LiteralPath $put) { Get-Content -LiteralPath $put -Encoding UTF8 })
    $dirty = @(Status | ForEach-Object { $_.Substring(3).Trim('"') } | Where-Object { $files -contains $_ -and $mine -notcontains $_ })
    if ($dirty.Count -gt 0) { throw ('not committed in the copy: ' + ($dirty -join ', ')) }
    Git-Copy restore "--source=$top" --worktree '--' @files
    Set-Content -LiteralPath $put -Value @(@($mine) + $files | Where-Object { $_ } | Sort-Object -Unique) -Encoding UTF8
    Set-Content -LiteralPath (Join-Path $Out 'top.txt') -Value $top -Encoding ASCII
    Say ('' + $files.Count + ' files of ' + $top.Substring(0, 8) + ' are in')
}

function Unity([string]$name, [string]$method, [string[]]$more) {
    Guard
    $exe = @('C:\Program Files\Unity\Hub\Editor\6000.3.11f1\Editor\Unity.exe', 'D:\Unity\Hub\Editor\6000.3.11f1\Editor\Unity.exe', 'D:\Unity\6000.3.11f1\Editor\Unity.exe') | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    if (-not $exe) { throw 'Unity 6000.3.11f1 was not found.' }
    $log = Join-Path $Out ('unity_' + $name + '.log')
    $arguments = @('-batchmode', '-projectPath', ('"' + $Copy + '"'), '-executeMethod', $method, '-logFile', ('"' + $log + '"')) + $more
    $began = Get-Date
    Say ('unity ' + $name + ' starts, C: ' + (Free) + ' GB free')
    $p = Start-Process -FilePath $exe -ArgumentList $arguments -PassThru -WindowStyle Hidden
    $null = $p.Handle
    # Our own process only: ended when it takes too long or the disk runs low.
    while (-not $p.WaitForExit(3000)) {
        $late = ((Get-Date) - $began).TotalMinutes -gt $Minutes
        if ($late -or (Free) -lt $KeepFree) { & taskkill.exe /PID $p.Id /T /F | Out-Null; Say ('ended our own process ' + $p.Id + ', late: ' + $late + ', C: ' + (Free) + ' GB free'); return }
    }
    Say ('unity ' + $name + ' done, exit ' + $p.ExitCode + ', ' + [int]((Get-Date) - $began).TotalSeconds + ' s, C: ' + (Free) + ' GB free')
    Select-String -LiteralPath $log -Pattern 'error CS\d+|^(\w+)?Exception:|Shader error|\[PawnSkin\]|\[PieceModels|\[MenuPieces\]|\[SwordBodies\]|m from its wrist' | ForEach-Object { $_.Line.Trim() } | Select-Object -Unique -First 30 | ForEach-Object { Say ('  LOG ' + $_) }
}

function Make-Bodies([string[]]$what) {
    $ErrorActionPreference = 'Continue'
    $env:PYTHONDONTWRITEBYTECODE = '1'
    & $Python (In-Copy 'Tools/CharacterSkins/make.py') @what 2>&1 | ForEach-Object { Say ('  ' + $_) }
    if ($LASTEXITCODE -ne 0) { throw 'make.py failed' }
}

function Film([string]$to, [string]$which, [string]$only) {
    New-Item -ItemType Directory -Force -Path $to | Out-Null
    $more = @('-skinPieces', $which, '-skinOut', ('"' + $to + '"'))
    if ($only) { $more += @('-skinOnly', $only) }
    Unity ('film_' + (Split-Path $to -Leaf)) 'ChessFight.RagdollLab.Editor.CharacterSkinFilm.RunBatch' $more
    if (Test-Path -LiteralPath (Join-Path $to 'film.txt')) { Get-Content -LiteralPath (Join-Path $to 'film.txt') -Encoding UTF8 }
    Get-ChildItem -LiteralPath $to -File | ForEach-Object { Say ('  ' + $_.Name + ' ' + [math]::Round($_.Length / 1MB, 2) + ' MB') }
}

switch ($Run) {
    'state' {
        Say ('copy at ' + (Git-Copy rev-parse --short HEAD) + ', C: ' + (Free) + ' GB, Unity on it: ' + @(On-Copy).Count)
        Status | Select-Object -First 40
        foreach ($p in 'python', 'python3', 'py') { if (Get-Command $p -ErrorAction SilentlyContinue) { $ErrorActionPreference = 'Continue'; Say ($p + ': ' + (& $p -c 'import sys; print(sys.version.split()[0], end=str()); import numpy; print(chr(32) + numpy.__version__)' 2>&1 | Select-Object -Last 1)); $ErrorActionPreference = 'Stop' } }
        if (Get-Command ffmpeg -ErrorAction SilentlyContinue) { Say 'ffmpeg is here' }
    }
    'old' {
        Guard
        if (-not (Test-Path -LiteralPath $found)) { Set-Content -LiteralPath $found -Value (@((Git-Copy rev-parse HEAD)) + @(Status)) -Encoding UTF8 }
        Put-In $film
    }
    'measure' {
        Guard
        if (Test-Path -LiteralPath $put) { if (@(Get-Content -LiteralPath $put -Encoding UTF8) -like '*.fbx') { throw 'The corrected bodies are in the copy already.' } }
        if (-not (Test-Path -LiteralPath $found)) { Set-Content -LiteralPath $found -Value (@((Git-Copy rev-parse HEAD)) + @(Status)) -Encoding UTF8 }
        Put-In '^Assets/Scripts/'
        Unity 'measure' 'ChessFight.RagdollLab.Editor.SwordBodyMeasure.Run' @('-quit')
        if (-not (Test-Path -LiteralPath (In-Copy $sword))) { throw ($sword + ' was not written') }
        Copy-Item -LiteralPath (In-Copy $sword), (In-Copy ($sword + '.meta')) -Destination $Out -Force
    }
    'new' {
        Guard
        if (-not (Test-Path -LiteralPath $found)) { Set-Content -LiteralPath $found -Value (@((Git-Copy rev-parse HEAD)) + @(Status)) -Encoding UTF8 }
        Put-In
        if (-not (Test-Path -LiteralPath (In-Copy $sword))) { throw ($sword + ' is neither on the branch nor in the copy: run "measure" first') }
        Make-Bodies @()
        Unity 'bake' 'ChessFight.RagdollLab.Editor.PieceModelBaker.BakeSkins' @('-quit')
        Unity 'swords' 'ChessFight.RagdollLab.Editor.SwordBodyMeasure.Run' @('-quit')
        Status | ForEach-Object { Say ('  ' + $_) }
    }
    'film' {
        Film (Join-Path $Out $Tag) $Pieces $Only
    }
    'emotes' {
        foreach ($piece in ($Pieces -split ',')) {
            if (-not (Test-Path -LiteralPath (In-Copy ('Assets/Scripts/RagdollLabEditor/' + $piece + 'EmoteCheck.cs')))) { Say ($piece + ' has no emotes'); continue }
            Unity ('emotes_' + $piece + '_' + $Tag) ('ChessFight.RagdollLab.Editor.' + $piece + 'EmoteCheck.RunBatch') @()
            $to = Join-Path $Out ($Tag + '\emotes_' + $piece)
            New-Item -ItemType Directory -Force -Path $to | Out-Null
            Copy-Item -Path (Join-Path $Copy ('Logs\' + $piece + 'EmoteCheck\*')) -Destination $to -Force
            foreach ($t in 'assets.txt', 'emotes.txt') { if (Test-Path -LiteralPath (Join-Path $to $t)) { Get-Content -LiteralPath (Join-Path $to $t) -Encoding UTF8 } }
        }
    }
    'sword' {
        foreach ($check in @('feel', 'SwordHitFeel'), @('charge', 'SwordChargeFilm')) {
            $began = Get-Date
            Unity ('sword_' + $check[0] + '_' + $Tag) ('ChessFight.RagdollLab.Editor.' + $check[1] + 'Check.RunPlayBatch') @()
            $to = Join-Path $Out ($Tag + '\sword_' + $check[0])
            New-Item -ItemType Directory -Force -Path $to | Out-Null
            Get-ChildItem -LiteralPath (Join-Path $Copy ('Logs\' + $check[1])) -File | Where-Object { $_.LastWriteTime -ge $began } | Copy-Item -Destination $to -Force
            if (Test-Path -LiteralPath (Join-Path $to 'report.txt')) { Get-Content -LiteralPath (Join-Path $to 'report.txt') -Encoding UTF8 }
        }
    }
    'lobby' {
        Unity ('lobby_' + $Tag) 'ChessFight.PawnRush.Editor.LobbyTabsCapture.RunPlayBatch' @('-captureLanguage', 'ko', '-captureOnly', '1_,4_,10p')
        $to = Join-Path $Out ($Tag + '\lobby')
        New-Item -ItemType Directory -Force -Path $to | Out-Null
        Copy-Item -Path (Join-Path $Copy 'Logs\LobbyTabsCapture\*') -Destination $to -Recurse -Force
        Get-ChildItem -LiteralPath $to -Recurse -File | ForEach-Object { Say ('  ' + $_.Name) }
    }
    'keep' {
        $to = Join-Path $Out 'files'
        $before = @(Get-Content -LiteralPath $found -Encoding UTF8 | Select-Object -Skip 1)
        $files = @(Status | Where-Object { $before -notcontains $_ -and $_.Substring(0, 2) -notmatch 'D' } | ForEach-Object { $_.Substring(3).Trim('"') })
        foreach ($file in $files) {
            $at = Join-Path $to ($file -replace '/', '\')
            New-Item -ItemType Directory -Force -Path (Split-Path $at -Parent) | Out-Null
            Copy-Item -LiteralPath (In-Copy $file) -Destination $at -Force
        }
        Set-Content -LiteralPath (Join-Path $Out 'files.txt') -Value $files -Encoding UTF8
        Say ('' + $files.Count + ' files kept in ' + $to); $files
    }
    'instead' {
        if (-not (Test-Path -LiteralPath (Join-Path $Out 'files.txt'))) { throw 'Run "keep" first: this puts other bodies into the copy.' }
        $bodies = @(Get-Content -LiteralPath (Join-Path $Out 'files.txt') -Encoding UTF8 | Where-Object { $_ -match '(Rook|Bishop)\w*\.fbx$' })
        foreach ($number in 1, 2) {
            Git-Copy checkout '--' @bodies
            Make-Bodies @('rook', 'bishop', '--instead', $number)
            Unity ('bake_instead_' + $number) 'ChessFight.RagdollLab.Editor.PieceModelBaker.BakeSkins' @('-quit')
            Film (Join-Path $Out ('instead_' + $number)) 'Rook,Bishop' 'near'
        }
    }
    'commit' {
        if (-not $Branch -or -not $Repo) { throw 'Say where and to which branch: -Repo <a clone that pushes> -Branch <this session''s own>' }
        $kept = Join-Path $Out 'files'
        $top = (Get-Content -LiteralPath (Join-Path $Out 'top.txt')).Trim()
        $files = @(Get-Content -LiteralPath (Join-Path $Out 'files.txt') -Encoding UTF8 | Where-Object { $_ -match $made })
        $dir = (& git -C $Repo rev-parse --absolute-git-dir).Trim()
        function Git-Repo { $ErrorActionPreference = 'Continue'; & git "--git-dir=$dir" "--work-tree=$kept" -C $kept -c gc.auto=0 -c maintenance.auto=false -c core.quotepath=false @args; if ($LASTEXITCODE -ne 0) { throw ('git ' + ($args -join ' ') + ' failed') } }
        Git-Repo fetch --quiet --no-auto-maintenance origin $Source
        $env:GIT_INDEX_FILE = Join-Path $Out 'index'
        try {
            Git-Repo read-tree $top
            Git-Repo add '--' @files
            $tree = (Git-Repo write-tree).Trim()
            $message = Join-Path $Out 'message.txt'
            [System.IO.File]::WriteAllText($message, "R1171: The six bodies, corrected by Tools/CharacterSkins and baked in Unity`n`nResources/SwordBodies.asset holds what Sword Fight goes by, measured on the bodies before them.`n", (New-Object System.Text.UTF8Encoding $false))
            # What the branch holds from an earlier run stays as the second parent, so that the push needs no force.
            $parents = @('-p', $top)
            $held = [string](Git-Repo ls-remote origin ('refs/heads/' + $Branch))
            if ($held) { Git-Repo fetch --quiet --no-auto-maintenance origin $Branch; $parents += @('-p', $held.Substring(0, 40)) }
            $commit = (Git-Repo commit-tree $tree @parents -F $message).Trim()
        }
        finally { Remove-Item Env:GIT_INDEX_FILE }
        Git-Repo diff --stat $top $commit
        foreach ($file in @(Git-Repo diff --name-only $top $commit)) {
            if ($file -like '*.fbx' -and -not ([string](Git-Repo cat-file blob ($commit + ':' + $file) | Select-Object -First 1)).StartsWith('version https://git-lfs')) { throw ($file + ' is not a Git LFS pointer') }
        }
        Git-Repo push origin ($commit + ':refs/heads/' + $Branch)
        Say ('commit ' + $commit + ' is on ' + $Branch)
    }
    'back' {
        if (@(On-Copy).Count -gt 0) { throw 'A Unity is open on the copy.' }
        if (-not (Test-Path -LiteralPath $found)) { throw 'The copy was not changed by this script.' }
        $lines = @(Get-Content -LiteralPath $found -Encoding UTF8)
        $before = @($lines | Select-Object -Skip 1)
        foreach ($line in (Status)) {
            if ($before -contains $line) { continue }
            $file = $line.Substring(3).Trim('"')
            if ($line.StartsWith('??')) { Remove-Item -LiteralPath (In-Copy $file) -Force } else { Git-Copy checkout '--' $file }
        }
        foreach ($folder in 'Tools\CharacterSkins\__pycache__', 'Tools\CharacterSkins') {
            $at = Join-Path $Copy $folder
            if ((Test-Path -LiteralPath $at) -and @(Get-ChildItem -LiteralPath $at -Recurse -File).Count -eq 0) { Remove-Item -LiteralPath $at -Recurse -Force }
        }
        $same = -not (Compare-Object @($before) @(Status))
        Say ('the copy is back at ' + (Git-Copy rev-parse --short HEAD) + ' (was ' + $lines[0].Substring(0, 8) + '), its own changes the same: ' + $same)
        Move-Item -LiteralPath $found -Destination (Join-Path $Out ('found_' + (Get-Date -Format 'HHmmss') + '.txt'))
        Remove-Item -LiteralPath $put -Force -ErrorAction SilentlyContinue
        Status
    }
}
