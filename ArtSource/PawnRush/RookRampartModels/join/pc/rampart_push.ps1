# R1153 (rook rampart): commits the rampart's models, pictures, materials and sounds to the work branch from this PC, because the cloud container cannot
# reach GitHub's LFS check. Works in a small worktree of its own without a checkout; the project folder's own files, branch and index stay as they are.
#   powershell -NoProfile -ExecutionPolicy Bypass -File rampart_push.ps1 -Pass 7            (-Dry: everything but the push)
param([Parameter(Mandatory = $true)][string]$Pass, [switch]$Dry, [string]$Mine = 'claude/project-thread-24rktz')
$ErrorActionPreference = 'Stop'
$root = 'C:\Users\trews\OneDrive\Desktop\chess5555\ChessFight'
$here = Join-Path $root 'Logs\rampart_unity'
$tree = 'C:\cf-rr-push'
$branch = 'claude/project-thread-kmc770'
$own = '^(Assets/Resources/RookRampart(Sfx)?(\.meta$|/)|Assets/Art/RookRampart(\.meta$|/))'
$message = Join-Path $here 'push_message.txt'

# git with its messages as plain lines; a failure stops the script.
function Run([string[]]$a) {
    $old = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    $lines = & git.exe $a 2>&1 | ForEach-Object { "$_" }
    $code = $LASTEXITCODE
    $ErrorActionPreference = $old
    if ($code -ne 0) { throw ('git ' + ($a -join ' ') + ' ended with ' + $code + ': ' + (($lines | Select-Object -Last 6) -join ' / ')) }
    $lines
}

# This PC pushes to a branch of its own (-Mine: the one its Claude session may push to); the work branch takes it over afterwards. One of the two always
# contains the other: go on from that one. The PC's branch may not be there yet.
function Newest {
    $there = @($branch, $Mine | Where-Object { (Run @('-C', $root, 'ls-remote', '--heads', 'origin', $_)) -match 'refs/heads/' })
    $tips = @($there | ForEach-Object { Run @('-C', $root, 'fetch', 'origin', $_) | Out-Null; Run @('-C', $root, 'rev-parse', 'FETCH_HEAD') })
    if ($there -notcontains $branch) { throw ($branch + ' is not on GitHub') }
    if ($tips.Count -eq 1) { return $tips[0] }
    & git.exe -C $root merge-base --is-ancestor $tips[0] $tips[1]
    if ($LASTEXITCODE -eq 0) { return $tips[1] }
    & git.exe -C $root merge-base --is-ancestor $tips[1] $tips[0]
    if ($LASTEXITCODE -eq 0) { return $tips[0] }
    throw ($branch + ' and ' + $Mine + ' have grown apart')
}

if (Test-Path -LiteralPath $tree) { throw ($tree + ' is already there') }
if (((Get-PSDrive C).Free / 1GB) -lt 3.5) { throw 'Too little room on C:' }
if (-not (Test-Path -LiteralPath $message)) { throw 'push_message.txt is missing' }
$env:GIT_LFS_SKIP_SMUDGE = '1'
$base = Newest
Write-Output ('on top of ' + $base)
Run @('-C', $root, 'worktree', 'add', '--no-checkout', '--detach', $tree, $base) | Select-Object -Last 1
try {
    Run @('-C', $tree, 'read-tree', 'HEAD')
    Run @('-C', $tree, 'checkout-index', '-f', '.gitattributes')
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $names = @()
    foreach ($zip in @(Get-ChildItem -LiteralPath $here -Filter ('pass' + $Pass + '_*.zip') | Sort-Object Name)) {
        $z = [System.IO.Compression.ZipFile]::OpenRead($zip.FullName)
        try {
            foreach ($e in $z.Entries) {
                if ($e.FullName.EndsWith('/') -or $e.FullName -notmatch $own) { continue }
                $to = Join-Path $tree ($e.FullName -replace '/', '\')
                New-Item -ItemType Directory -Force -Path (Split-Path $to -Parent) | Out-Null
                [System.IO.Compression.ZipFileExtensions]::ExtractToFile($e, $to, $true)
                $names += $e.FullName
            }
        } finally { $z.Dispose() }
    }
    $names = @($names | Sort-Object -Unique)
    Write-Output ('files: ' + $names.Count)
    if ($names.Count -eq 0) { throw ('no pass' + $Pass + '_*.zip in ' + $here) }
    # A pass's zips hold only what changed, and nothing else is checked out here: what is missing in this folder must stay on the branch.
    $tops = @('Assets/Resources/RookRampart', 'Assets/Art/RookRampart', 'Assets/Resources/RookRampartSfx', 'Assets/Resources/RookRampartSfx.meta' | Where-Object { Test-Path -LiteralPath (Join-Path $tree ($_ -replace '/', '\')) })
    Run (@('-C', $tree, 'add', '--ignore-removal', '--') + $tops) | Select-Object -Last 1
    $staged = @(Run @('-C', $tree, 'diff', '--cached', '--name-only'))
    $gone = @(Run @('-C', $tree, 'diff', '--cached', '--name-only', '--diff-filter=D'))
    Write-Output ('staged: ' + $staged.Count + ', removed: ' + $gone.Count)
    if ($gone.Count -gt 0) { throw ('files would be removed: ' + (($gone | Select-Object -First 5) -join ', ')) }
    $old = @(Run @('-C', $tree, 'ls-files', '--', 'Assets/Resources/RookRampart/Models') | Where-Object { $_ -like '*.fbx' -and $names -notcontains $_ })
    Write-Output ('models on the branch that this pass did not make: ' + $old.Count + ' ' + ($old -join ', '))
    $strange = @($staged | Where-Object { $_ -notmatch $own })
    if ($strange.Count -gt 0) { throw ('strange files staged: ' + (($strange | Select-Object -First 5) -join ', ')) }
    Run @('-C', $tree, '-c', 'user.name=Claude', '-c', 'user.email=noreply@anthropic.com', 'commit', '-q', '-F', $message)
    # Models, pictures and sounds must have gone in as LFS pointers.
    $big = @($names | Where-Object { $_ -match '\.(fbx|png|wav|ogg)$' })
    $pointers = @(Run @('-C', $tree, 'lfs', 'ls-files', '--name-only', 'HEAD') | Where-Object { $_ -match $own })
    $plain = @($big | Where-Object { $pointers -notcontains $_ })
    Write-Output ('models, pictures and sounds: ' + $big.Count + ', not as LFS: ' + $plain.Count)
    if ($plain.Count -gt 0) { throw 'Some models, pictures or sounds are not LFS pointers: nothing pushed.' }
    Write-Output ('commit ' + (Run @('-C', $tree, 'rev-parse', '--short', 'HEAD')))
    if (-not $Dry) {
        Run @('-C', $tree, 'push', 'origin', ('HEAD:refs/heads/' + $Mine)) | Select-Object -Last 4
        Write-Output 'pushed'
    }
} finally {
    & git.exe -C $root worktree remove --force $tree
    Write-Output ('worktree gone: ' + (-not (Test-Path -LiteralPath $tree)))
}
