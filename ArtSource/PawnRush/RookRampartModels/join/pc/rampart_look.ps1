# R1153 (rook rampart): puts one pass's Unity pictures (as JPG) on the work branch, in Docs/PawnRush/Checks like the other maps' check pictures.
# Works in a small worktree of its own without a checkout; the project folder's own files, branch and index stay as they are.
#   powershell -NoProfile -ExecutionPolicy Bypass -File rampart_look.ps1 -Pass 6
param([Parameter(Mandatory = $true)][string]$Pass, [string]$Mine = 'claude/project-thread-rk73y4')
$ErrorActionPreference = 'Stop'
$root = 'C:\Users\trews\OneDrive\Desktop\chess5555\ChessFight'
$here = Join-Path $root 'Logs\rampart_unity'
$tree = 'C:\cf-rr-look'
$branch = 'claude/project-thread-kmc770'
$folder = 'Docs/PawnRush/Checks/RookRampart_2026-12-25'
$from = @('shots', 'walk' | ForEach-Object { Join-Path $here ('out\pass' + $Pass + '\' + $_) } | Where-Object { Test-Path -LiteralPath $_ })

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
$pictures = @($from | ForEach-Object { Get-ChildItem -LiteralPath $_ -Filter 'rr_*.png' } | Sort-Object Name)
if ($pictures.Count -eq 0) { throw ('no pictures of pass ' + $Pass) }
$env:GIT_LFS_SKIP_SMUDGE = '1'
$base = Newest
Write-Output ('on top of ' + $base)
Run @('-C', $root, 'worktree', 'add', '--no-checkout', '--detach', $tree, $base) | Select-Object -Last 1
try {
    Run @('-C', $tree, 'read-tree', 'HEAD')
    Run @('-C', $tree, 'checkout-index', '-f', '.gitattributes')
    $to = Join-Path $tree ($folder -replace '/', '\')
    New-Item -ItemType Directory -Force -Path $to | Out-Null
    Add-Type -AssemblyName System.Drawing
    $jpg = [System.Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object { $_.MimeType -eq 'image/jpeg' }
    $quality = New-Object System.Drawing.Imaging.EncoderParameters 1
    $quality.Param[0] = New-Object System.Drawing.Imaging.EncoderParameter ([System.Drawing.Imaging.Encoder]::Quality, [long]92)
    foreach ($p in $pictures) {
        $image = [System.Drawing.Image]::FromFile($p.FullName)
        try { $image.Save((Join-Path $to ($p.BaseName + '.jpg')), $jpg, $quality) } finally { $image.Dispose() }
    }
    foreach ($text in 'shots\shots.txt', 'validation\rampart.txt', 'validation\play.txt', 'pass.txt') {
        $said = Join-Path $here ('out\pass' + $Pass + '\' + $text)
        if (Test-Path -LiteralPath $said) { Copy-Item -LiteralPath $said -Destination (Join-Path $to ([System.IO.Path]::GetFileName($text))) -Force }
    }
    Run @('-C', $tree, 'add', '--', $folder) | Select-Object -Last 1
    $staged = @(Run @('-C', $tree, 'diff', '--cached', '--name-only'))
    $strange = @($staged | Where-Object { $_ -notlike ($folder + '/*') })
    if ($strange.Count -gt 0) { throw ('strange files staged: ' + (($strange | Select-Object -First 5) -join ', ')) }
    if ($staged.Count -eq 0) { Write-Output 'the pictures are already there'; return }
    $words = "R1153: the rook rampart's pictures from Unity, pass " + $Pass + "`n`nBatch pictures of the map in Play (RookRampartPlayShots) with both checks' reports; not yet seen by the user in Unity.`n`nCo-Authored-By: Claude Opus 5.6 <noreply@anthropic.com>`nClaude-Session: https://claude.ai/code/session_01Qa4SF25jinyGQtikQDpbEo`n"
    $message = Join-Path $here 'look_message.txt'
    [System.IO.File]::WriteAllText($message, $words, (New-Object System.Text.UTF8Encoding $false))
    Run @('-C', $tree, '-c', 'user.name=Claude', '-c', 'user.email=noreply@anthropic.com', 'commit', '-q', '-F', $message)
    $pointers = @(Run @('-C', $tree, 'lfs', 'ls-files', '--name-only', 'HEAD') | Where-Object { $_ -like ($folder + '/*') })
    Write-Output ('pictures: ' + $pictures.Count + ', as LFS: ' + $pointers.Count)
    if ($pointers.Count -lt $pictures.Count) { throw 'Some pictures are not LFS pointers: nothing pushed.' }
    Write-Output ('commit ' + (Run @('-C', $tree, 'rev-parse', '--short', 'HEAD')))
    Run @('-C', $tree, 'push', 'origin', ('HEAD:refs/heads/' + $Mine)) | Select-Object -Last 4
    Write-Output 'pushed'
} finally {
    & git.exe -C $root worktree remove --force $tree
    Write-Output ('worktree gone: ' + (-not (Test-Path -LiteralPath $tree)))
}
