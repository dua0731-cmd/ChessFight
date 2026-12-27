# Tests the Steam lobby probe without Steam: its own sources on the made-up Steam of Test/FakeSteamworks.cs, both PCs in one
# program and a clock that runs as fast as it can. Then the console program itself for a few seconds: as each side, its keys
# coming from a pipe, and once more in a hidden window of its own with real keys. At last the build against the real
# Steamworks.NET - compiled, not started - and what lies in the zip. The reports of all cases: Temp/SteamLobbyProbe/test/samples.
param([string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor')
$ErrorActionPreference = 'Stop'
$repo = (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent) -replace '\\', '/'
$exe = & "$PSScriptRoot/Build-SteamLobbyProbe.ps1" -Tests -UnityEditor $UnityEditor
$samples = "$(Split-Path $exe -Parent)/samples"
if (Test-Path $samples) { Remove-Item -Recurse -Force -LiteralPath $samples }
& $exe all $samples $repo
if ($LASTEXITCODE -ne 0) { throw '가짜 Steam 시험이 실패했습니다.' }

# The keys: 1; or 2 and the four figures.
foreach ($keys in '1', '24821')
{
    Write-Output ''; Write-Output "===== 콘솔 프로그램, $($keys[0])번을 눌렀을 때(가짜 Steam, 진짜 시계로 몇 초) ====="
    $keys | & $exe console $keys[0]
    if ($LASTEXITCODE -ne 0) { throw '콘솔 시험이 실패했습니다.' }
}

# A pipe has no Enter left lying in it. So: a window, and a user who ends every word with Enter. It must not close by itself.
Write-Output ''; Write-Output '===== 콘솔 프로그램, 숨긴 창에서 진짜 키로 2번을 누르고 치는 것마다 Enter(가짜 Steam, 10초쯤) ====='
$log = "$(Split-Path $exe -Parent)/keys.txt"
if (Test-Path $log) { Remove-Item -LiteralPath $log }
$window = Start-Process -FilePath $exe -ArgumentList 'console', 'keys', "`"$log`"" -WindowStyle Hidden -PassThru
$null = $window.Handle      # (or its exit code is not kept)
if (-not $window.WaitForExit(90000)) { Stop-Process -Id $window.Id -Force; throw '키 시험이 1분 30초 안에 끝나지 않았습니다.' }
if (Test-Path $log) { Get-Content -LiteralPath $log -Encoding UTF8 | Select-Object -Last 3 }
if ($window.ExitCode -ne 0) { throw '키 시험이 실패했습니다.' }

Write-Output ''; Write-Output '===== 진짜 Steamworks.NET 소스로 컴파일(켜지 않음) ====='
& "$PSScriptRoot/Build-SteamLobbyProbe.ps1" -UnityEditor $UnityEditor

Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [IO.Compression.ZipFile]::OpenRead("$repo/Temp/SteamLobbyProbe/SteamLobbyProbe.zip")
try
{
    $names = @($zip.Entries | ForEach-Object FullName)
    if (Compare-Object $names @('SteamLobbyProbe.exe', 'steam_api64.dll', 'steam_appid.txt', 'README.txt')) { throw "zip에 든 파일이 다릅니다: $($names -join ', ')" }
    $reader = New-Object IO.StreamReader($zip.GetEntry('README.txt').Open(), [Text.Encoding]::UTF8)
    $guide = $reader.ReadToEnd(); $reader.Close()
}
finally { $zip.Dispose() }
foreach ($words in '첫째 PC에서 1', '다운로드 지역', '암호가 맞는데도', '정원을 2에서 1로 줄여', '이 시험으로 모른다') { if (-not $guide.Contains($words)) { throw "zip의 안내에 이 말이 없습니다: $words" } }
if ($guide.Contains('|---|')) { throw 'zip의 안내에 결과 읽는 장이 섞여 들어갔습니다.' }
Write-Output "zip에 든 것: $($names -join ', ')(안내 $($guide.Length)자)"
Write-Output '모두 통과했습니다.'
