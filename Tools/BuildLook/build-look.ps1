# Pictures of what a finished build draws, taken in a COPY of that build and without a window (BuildLook.cs says how and why).
#
#   powershell -ExecutionPolicy Bypass -File Tools\BuildLook\build-look.ps1 -Copy E:\somewhere\12.18 -Out E:\somewhere\shots\12.18 -Courses "Early_1-1,Mid_2-1,Late_3-1" -Walk 12
#
# The copy is changed (its product name, two lists of assemblies, the Steam library's name, one more DLL), so it works only in a
# folder that holds a file LOOK_COPY.txt: put one there by hand after copying a build. The build it was copied from, the player's
# saved settings and logs are not touched; the settings are read before and after and compared.
param(
    [Parameter(Mandatory = $true)][string]$Copy,
    [Parameter(Mandatory = $true)][string]$Out,
    [string]$Courses = 'Early_1-1',
    [string]$Size = '1600x900,2560x1440',
    [int]$Walk = 0,
    [string]$Sets = '',
    [string]$Unity = '',
    # Without a window a build takes Direct3D 11 by itself; with one, on JY's PC, it takes 12.
    [ValidateSet('d3d12', 'd3d11')][string]$Api = 'd3d12',
    [int]$Minutes = 15
)
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$latin = [Text.Encoding]::GetEncoding(28591)

if (-not (Test-Path -LiteralPath (Join-Path $Copy 'LOOK_COPY.txt'))) { throw "No LOOK_COPY.txt in $Copy : this script changes the build it is given, so it takes only a marked copy." }
$exe = Get-ChildItem -LiteralPath $Copy -Filter *.exe | Where-Object { Test-Path -LiteralPath (Join-Path $Copy ($_.BaseName + '_Data')) } | Select-Object -First 1
if ($null -eq $exe) { throw "No game in $Copy" }
$data = Join-Path $Copy ($exe.BaseName + '_Data')
$managed = Join-Path $data 'Managed'
if (-not (Test-Path -LiteralPath (Join-Path $managed 'ChessFight.PawnRush.dll'))) { throw "Not a Mono build: no ChessFight.PawnRush.dll in $managed" }
New-Item -ItemType Directory -Force -Path $Out | Out-Null

function Settings {
    $key = 'HKCU:\Software\DefaultCompany\ChessFighter'
    if (-not (Test-Path $key)) { return 'none' }
    $item = Get-Item $key
    ($item.GetValueNames() | Sort-Object | ForEach-Object { $_ + '=' + (@($item.GetValue($_)) -join ' ') }) -join "`n"
}
$before = Settings

# 1. Its own product name (same length, so the file keeps its shape): its own settings, its own logs.
$manager = Join-Path $data 'globalgamemanagers'
if (-not (Test-Path -LiteralPath $manager)) { throw "No globalgamemanagers in $data (a build packed into data.unity3d cannot be renamed this way)" }
$bytes = [IO.File]::ReadAllBytes($manager)
$text = $latin.GetString($bytes)
$prefix = -join ([char]12, [char]0, [char]0, [char]0)
$changed = 0
$at = $text.IndexOf($prefix + 'ChessFighter', [StringComparison]::Ordinal)
while ($at -ge 0) {
    $latin.GetBytes('ChessFightLk').CopyTo($bytes, $at + 4)
    $changed++
    $at = $text.IndexOf($prefix + 'ChessFighter', $at + 4, [StringComparison]::Ordinal)
}
if ($changed -gt 0) { [IO.File]::WriteAllBytes($manager, $bytes) }
elseif ($text.IndexOf($prefix + 'ChessFightLk', [StringComparison]::Ordinal) -lt 0) { throw 'The product name was not found: it would use the player''s own settings. Stopped.' }
$info = Join-Path $data 'app.info'
if (Test-Path -LiteralPath $info) { [IO.File]::WriteAllText($info, ([IO.File]::ReadAllText($info) -replace 'ChessFighter', 'ChessFightLk')) }

# 2. No Steam: nobody is shown as playing, nothing goes online. A development build does not listen for the editor either
#    (a program at a new place that listens makes Windows ask the person at the PC about its firewall).
Get-ChildItem -LiteralPath $data -Recurse -Filter steam_api64.dll | ForEach-Object { Rename-Item -LiteralPath $_.FullName -NewName 'steam_api64.dll.off' }
$boot = Join-Path $data 'boot.config'
if (Test-Path -LiteralPath $boot) { [IO.File]::WriteAllLines($boot, @([IO.File]::ReadAllLines($boot) | Where-Object { $_ -notmatch '^(player-connection|wait-for-managed-debugger|wait-for-native-debugger)' })) }

# 3. The driver, compiled against this very build.
if ($Unity -eq '') {
    $Unity = Get-ChildItem 'C:\Program Files\Unity\Hub\Editor' -Directory | Sort-Object Name -Descending | Select-Object -First 1 -ExpandProperty FullName
}
$unityData = Join-Path $Unity 'Editor\Data'
$csc = Get-ChildItem -LiteralPath $unityData -Recurse -Filter csc.dll -ErrorAction SilentlyContinue | Select-Object -First 1
$dotnet = Get-ChildItem -LiteralPath $unityData -Recurse -Filter dotnet.exe -ErrorAction SilentlyContinue | Select-Object -First 1
if ($null -eq $csc -or $null -eq $dotnet) { throw "No C# compiler under $unityData" }
$dll = Join-Path $managed 'CfBuildLook.dll'
$lines = @('-nologo', '-noconfig', '-nostdlib+', '-target:library', '-langversion:9', '-nowarn:0618,0619,1701,1702', "-out:`"$dll`"")
$lines += Get-ChildItem -LiteralPath $managed -Filter *.dll | Where-Object { $_.Name -ne 'CfBuildLook.dll' } | ForEach-Object { "-r:`"$($_.FullName)`"" }
$lines += "`"$(Join-Path $here 'BuildLook.cs')`""
$response = Join-Path $Out 'compile.rsp'
[IO.File]::WriteAllLines($response, $lines)
& $dotnet.FullName $csc.FullName "@$response"
if ($LASTEXITCODE -ne 0) { throw 'The driver did not compile against this build.' }

# 4. The two lists the player reads as it starts.
$file = Join-Path $data 'ScriptingAssemblies.json'
$json = [IO.File]::ReadAllText($file) | ConvertFrom-Json
if ($json.names -notcontains 'CfBuildLook.dll') {
    $json.names = @($json.names) + 'CfBuildLook.dll'
    $json.types = @($json.types) + 16
    [IO.File]::WriteAllText($file, ($json | ConvertTo-Json -Compress -Depth 6))
}
$file = Join-Path $data 'RuntimeInitializeOnLoads.json'
$json = [IO.File]::ReadAllText($file) | ConvertFrom-Json
if (@($json.root | Where-Object { $_.assemblyName -eq 'CfBuildLook' }).Count -eq 0) {
    $json.root = @($json.root) + [pscustomobject]@{ assemblyName = 'CfBuildLook'; nameSpace = ''; className = 'CfBuildLook'; methodName = 'Boot'; loadTypes = 1; isUnityClass = $false }
    [IO.File]::WriteAllText($file, ($json | ConvertTo-Json -Compress -Depth 6))
}

# 5. Settings a player had picked go into the copy's own key first, in a start of their own.
function Start-Copy([string[]]$more, [string]$log, [int]$limit) {
    $arguments = @('-batchmode', "-force-$Api", '-logFile', "`"$log`"", '-look', "`"$Out`"") + $more
    $process = Start-Process -FilePath $exe.FullName -ArgumentList $arguments -WorkingDirectory $Copy -PassThru -WindowStyle Hidden
    # Somebody may be working or playing at this PC.
    try { $process.PriorityClass = 'BelowNormal' } catch { }
    Write-Output "started $($exe.Name), process $($process.Id)"
    if (-not $process.WaitForExit($limit * 60000)) {
        Stop-Process -Id $process.Id -Force
        Write-Output "stopped after $limit minutes: see $log"
    }
}
if ($Sets -ne '') { Start-Copy @('-lookSets', $Sets) (Join-Path $Out 'sets.log') 5 }
Start-Copy @('-lookCourses', $Courses, '-lookSize', $Size, '-lookWalk', "$Walk") (Join-Path $Out 'player.log') $Minutes

# 6. Smaller files to look at and send.
Add-Type -AssemblyName System.Drawing
$codec = [Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object { $_.MimeType -eq 'image/jpeg' }
$quality = New-Object Drawing.Imaging.EncoderParameters 1
$quality.Param[0] = New-Object Drawing.Imaging.EncoderParameter ([Drawing.Imaging.Encoder]::Quality), ([long]95)
Get-ChildItem -LiteralPath $Out -Filter *.bmp | ForEach-Object {
    $picture = [Drawing.Image]::FromFile($_.FullName)
    $picture.Save([IO.Path]::ChangeExtension($_.FullName, '.jpg'), $codec, $quality)
    $picture.Dispose()
    Remove-Item -LiteralPath $_.FullName
}
if ((Settings) -eq $before) { Write-Output 'the player''s own settings: unchanged' } else { Write-Output 'WARNING: the player''s own settings changed while this ran (their game, or this copy?)' }
Get-Content -LiteralPath (Join-Path $Out 'notes.txt')
