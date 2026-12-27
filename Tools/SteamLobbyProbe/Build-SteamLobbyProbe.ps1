# Builds the Steam lobby probe (README.md) into Temp/SteamLobbyProbe, and one zip of it to carry to the second PC. The program
# is never started here: starting it signs into Steam with the account of this PC. It needs nothing but the .NET Framework 4
# that Windows 10 and 11 come with.
#   -AppId    480 is Valve's public test app; ours, once we have it
#   -Tests    the same sources against the made-up Steam of Test/ instead (Test-SteamLobbyProbe.ps1 runs that one)
param([int]$AppId = 480, [switch]$Tests, [string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor')
$ErrorActionPreference = 'Stop'
$repo = (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent) -replace '\\', '/'
$bin = "$repo/Temp/SteamLobbyProbe"; if ($Tests) { $bin += '/test' }
New-Item -ItemType Directory -Force -Path $bin | Out-Null

# The compiler comes with Unity (any version of it does), the references with Windows.
if (-not (Test-Path "$UnityEditor/Data/DotNetSdkRoslyn/csc.dll"))
{
    $other = Get-ChildItem 'C:/Program Files/Unity/Hub/Editor' -Directory -ErrorAction SilentlyContinue | Where-Object { Test-Path "$($_.FullName)/Editor/Data/DotNetSdkRoslyn/csc.dll" } | Sort-Object Name | Select-Object -Last 1
    if (-not $other) { throw 'Unity를 찾지 못했습니다. -UnityEditor 뒤에 Unity의 Editor 폴더를 적어 주세요.' }
    $UnityEditor = "$($other.FullName)/Editor"
}
$dotnet = "$UnityEditor/Data/NetCoreRuntime/dotnet.exe"; $csc = "$UnityEditor/Data/DotNetSdkRoslyn/csc.dll"
$framework = "$($env:SystemRoot -replace '\\', '/')/Microsoft.NET/Framework64/v4.0.30319"

$sources = @(Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' | ForEach-Object FullName)
$name = if ($Tests) { 'ProbeTests' } else { 'SteamLobbyProbe' }
$lines = @('-nologo', '-nostdlib+', '-langversion:7.3', '-optimize+', '-debug-', '-deterministic+', '-platform:x64', '-target:exe', "-out:`"$bin/$name.exe`"")
$lines += 'mscorlib', 'System', 'System.Core' | ForEach-Object { "-r:`"$framework/$_.dll`"" }
if ($Tests)
{
    $sources += Get-ChildItem -LiteralPath "$PSScriptRoot/Test" -Filter '*.cs' | ForEach-Object FullName
    $lines += '-main:SteamLobbyProbe.Test.ProbeTests'
}
else
{
    # The folder's name ends in a hash that changes with the package.
    $package = Get-ChildItem "$repo/Library/PackageCache" -Directory -Filter 'com.rlabrecque.steamworks.net@*' -ErrorAction SilentlyContinue | Sort-Object LastWriteTime | Select-Object -Last 1
    if (-not $package) { throw 'Steamworks.NET 패키지가 없습니다. Unity로 이 프로젝트를 한 번 열면 Library/PackageCache에 내려받습니다.' }
    $package = $package.FullName
    $sources += Get-ChildItem -LiteralPath "$package/Runtime" -Recurse -Filter '*.cs' | ForEach-Object FullName
    # Both words: the package takes steam_api64.dll only with them.
    $lines += '-define:STEAMWORKS_WIN;STEAMWORKS_X64'
}
$lines += $sources | ForEach-Object { "`"$_`"" }
[IO.File]::WriteAllLines("$bin/build.rsp", [string[]]$lines, (New-Object Text.UTF8Encoding($false)))
& $dotnet $csc '-noconfig' "@$bin/build.rsp" | ForEach-Object { Write-Host $_ }
if ($LASTEXITCODE -ne 0) { throw '컴파일하지 못했습니다.' }
Remove-Item -LiteralPath "$bin/build.rsp"
if ($Tests) { Write-Output "$bin/$name.exe"; return }

Copy-Item -LiteralPath "$package/Plugins/steam_api64.dll" -Destination $bin -Force
[IO.File]::WriteAllText("$bin/steam_appid.txt", "$AppId", (New-Object Text.ASCIIEncoding))
# For the second PC: how it is done, without the chapters on what the results mean, and readable in Notepad. One thing of those
# goes along all the same: what the full room of this test is, and is not.
$text = ([IO.File]::ReadAllText("$PSScriptRoot/README.md") -split '(?m)^## 5\. ')[0] -replace '\*\*|`', '' -replace '\[([^\]]+)\]\([^)]+\)', '$1' -replace '(?m)^## ', '■ ' -replace '(?m)^# ', ''
$text = $text.TrimEnd() + "`r`n`r`n■ 결과를 볼 때`r`n`r`n- 이 시험의 꽉 찬 방은 사람이 들어와서 찬 방이 아니라, 정원을 2에서 1로 줄여 꽉 차게 만든 방이다(계정이 둘뿐이라서). 사람이 들어와서 찬 방도 똑같은 시간에 사라지는지는 이 시험으로 모른다.`r`n- 결과 읽는 법은 게임 폴더의 Tools/SteamLobbyProbe/README.md 5장에 있다.`r`n"
[IO.File]::WriteAllText("$bin/README.txt", $text, (New-Object Text.UTF8Encoding($true)))
$files = 'SteamLobbyProbe.exe', 'steam_api64.dll', 'steam_appid.txt', 'README.txt' | ForEach-Object { "$bin/$_" }
Compress-Archive -LiteralPath $files -DestinationPath "$bin/SteamLobbyProbe.zip" -Force
Write-Output "만들었습니다(켜지는 않았습니다). 앱 번호 $AppId"
Write-Output "  이 PC에서 켤 것:      $bin/SteamLobbyProbe.exe"
Write-Output "  둘째 PC로 옮길 것:    $bin/SteamLobbyProbe.zip"
