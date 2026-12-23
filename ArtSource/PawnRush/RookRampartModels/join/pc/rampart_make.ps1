# R1153 (rook rampart): lays the castle's models on this PC with Blender, out of the prepared pieces on the work branch (join/pieces.npz), and packs them
# as pass<N>_files_1.zip for rampart_pass.ps1, with the scripts and materials of that branch beside them as pass<N>_code.zip.
# Writes only under Logs\rampart_unity.
#   powershell -NoProfile -ExecutionPolicy Bypass -File rampart_make.ps1 -Pass 5 [-Banner <Codex's picture>] [-Grass "1.125 1.337 0.86"]
# -Grass makes the lawn lighter once more each time: only for a new wish.
# -Code: only the scripts and materials, when the models stay as they are.
param([string]$Pass = '6', [string]$Banner = '', [string]$Grass = '', [switch]$Code, [int]$Minutes = 10)
$ErrorActionPreference = 'Stop'
$root = 'C:\Users\trews\OneDrive\Desktop\chess5555\ChessFight'
$here = Join-Path $root 'Logs\rampart_unity'
$blender = 'C:\Program Files (x86)\Steam\steamapps\common\Blender\blender.exe'
$branch = 'claude/project-thread-kmc770'
$make = Join-Path $here 'make'
$repo = Join-Path $make 'repo'
$join = Join-Path $repo 'ArtSource\PawnRush\RookRampartModels\join'
$zip = Join-Path $here ('pass' + $Pass + '_files_1.zip')

function Free { [math]::Round((Get-PSDrive C).Free / 1GB, 2) }
function Say([string]$t) { Write-Host ((Get-Date -Format 'HH:mm:ss') + ' ' + $t) }
function Git-Do([string[]]$what) {
    $ErrorActionPreference = 'Continue'  # git tells its progress on the error channel
    $said = & git -C $root @what 2>&1 | ForEach-Object { "$_" }
    if ($LASTEXITCODE -ne 0) { throw ('git ' + $what[0] + ': ' + ($said -join ' | ')) }
}

if (-not (Test-Path -LiteralPath $blender)) { throw 'Blender was not found.' }
if ((Free) -lt 4.0) { throw ('Only ' + (Free) + ' GB free on C:') }
if (Test-Path -LiteralPath $make) { Remove-Item -LiteralPath $make -Recurse -Force }  # this script's own folder
New-Item -ItemType Directory -Force -Path $repo | Out-Null
Git-Do @('fetch', 'origin', $branch)
$source = Join-Path $make 'source.zip'
Git-Do @('archive', '--format=zip', '-o', $source, 'FETCH_HEAD', 'ArtSource/PawnRush/RookRampartModels/join', 'ArtSource/PawnRush/RookRampartModels/preview', 'ArtSource/Common/ModelImportTemplate.fbx.meta')
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::ExtractToDirectory($source, $repo)
$scripts = Join-Path $here ('pass' + $Pass + '_code.zip')
if (Test-Path -LiteralPath $scripts) { Remove-Item -LiteralPath $scripts -Force }
$words = @('Dressing', 'Light', 'WayDecals', 'Flags', 'Fx' | ForEach-Object { 'Assets/Scripts/PawnRush/RookRampart' + $_ + '.cs'; 'Assets/Scripts/PawnRush/RookRampart' + $_ + '.cs.meta' })
$words += @('Assets/Scripts/PawnRush/RookRampartMovers.cs', 'Assets/Scripts/PawnRush/RookRampartBuilder.cs', 'Assets/Scripts/PawnRush/RookRampartBuilder.Devices.cs')
$words += @('Assets/Scripts/PawnRushEditor/RookRampartPlayShots.cs', 'Assets/Scripts/PawnRushEditor/RookRampartPlayShots.cs.meta', 'Assets/Resources/RookRampart/Materials', 'Assets/Art/RookRampart/Textures/RR_Banner_Albedo.png.meta')
Git-Do (@('archive', '--format=zip', '-o', $scripts, 'FETCH_HEAD') + $words)
Say ((Get-Item -LiteralPath $scripts).Name + ' made')
if ($Code) { return }

$more = @()
if ($Banner) {
    if (-not (Test-Path -LiteralPath $Banner)) { throw ('There is no ' + $Banner) }
    $more += ('"banner=' + $Banner + '"')
}
if ($Grass) {  # the lawn's picture as it went into the copy last
    $lawn = Join-Path $make 'lawn.png'
    foreach ($z in @(Get-ChildItem -LiteralPath $here -Filter '*.zip' | Where-Object { $_.FullName -ne $zip } | Sort-Object Name)) {
        $a = [System.IO.Compression.ZipFile]::OpenRead($z.FullName)
        try {
            $e = $a.Entries | Where-Object { $_.FullName -eq 'Assets/Art/RookRampart/Textures/RR_Lawn_Albedo.png' } | Select-Object -First 1
            if ($e) { [System.IO.Compression.ZipFileExtensions]::ExtractToFile($e, $lawn, $true); Say ('the lawn as it is: ' + $z.Name) }
        } finally { $a.Dispose() }
    }
    $more += @(('"lawn=' + $lawn + '"')) + ($Grass -split ' ')
}
$env:RR_REPO = $repo
$env:RR_WORK = Join-Path $make 'work'
$env:PYTHONDONTWRITEBYTECODE = '1'
$log = Join-Path $make 'blender.log'
$arguments = @('--background', '--factory-startup', '--python-exit-code', '7', '--python', ('"' + (Join-Path $join 'export.py') + '"'), '--python', ('"' + (Join-Path $join 'pc\pack.py') + '"'),
    '--', ('"' + (Join-Path $join 'pieces.npz') + '"'), 'models', ('"' + $zip + '"')) + $more
$began = Get-Date
$p = Start-Process -FilePath $blender -ArgumentList $arguments -PassThru -NoNewWindow -RedirectStandardOutput $log -RedirectStandardError ($log + '.err')
$null = $p.Handle
if (-not $p.WaitForExit($Minutes * 60000)) { & taskkill.exe /PID $p.Id /T /F | Out-Null; throw ('Blender took more than ' + $Minutes + ' minutes') }
$p.WaitForExit()
Say ('Blender done, exit code ' + $p.ExitCode + ', ' + [int]((Get-Date) - $began).TotalSeconds + ' s, C: ' + (Free) + ' GB free')
Select-String -LiteralPath $log -Pattern 'triangles|packed|picture|Error|Traceback' | ForEach-Object { $_.Line.Trim() }
if ($p.ExitCode -ne 0 -or -not (Test-Path -LiteralPath $zip)) { Get-Content -LiteralPath ($log + '.err') -Tail 15; throw 'The models were not made.' }
Say ((Get-Item -LiteralPath $zip).Name + ' ' + [math]::Round((Get-Item -LiteralPath $zip).Length / 1MB, 1) + ' MB')
