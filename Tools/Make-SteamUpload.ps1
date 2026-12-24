# R1190: writes the script steamcmd needs to put a finished Steam review build on Steam, after a last look at its folder.
# It uploads nothing and asks for no password (steamcmd asks for it in its own window; never write one into a file).
# The whole way, with the clicks on Valve's site before and after: Docs/Project/STEAM_REVIEW_BUILD.md.
#   Tools\Make-SteamUpload.ps1 -App 1234560 -Depot 1234561 -Build D:\ChessFight_Steam -Description "review 1"
# -Preview makes a script that only counts and lists the files at Valve's side, sending none.
param(
    [Parameter(Mandatory = $true)][uint32]$App,
    [Parameter(Mandatory = $true)][uint32]$Depot,
    [string]$Build = (Join-Path (Split-Path $PSScriptRoot -Parent) 'Builds/SteamReview'),
    [string]$Description = '',
    [string]$Out = (Join-Path (Split-Path $PSScriptRoot -Parent) 'Builds/SteamUpload'),
    [switch]$Preview
)
$ErrorActionPreference = 'Stop'
if ($App -eq 480 -or $Depot -eq 480) { throw '480은 밸브의 시험용 번호입니다. 우리 게임의 App ID와 Depot ID를 넣어 주세요.' }
if (!(Test-Path -LiteralPath $Build)) { throw "빌드 폴더가 없습니다: $Build" }
$Build = (Resolve-Path -LiteralPath $Build).ProviderPath.TrimEnd('\', '/')

# The build menu has checked it already (StoreBuildCheck). This catches a wrong or changed folder.
$wrong = @()
if (!(Test-Path -LiteralPath (Join-Path $Build 'ChessFight.exe'))) { $wrong += 'ChessFight.exe가 없습니다.' }
if (!(Test-Path -LiteralPath (Join-Path $Build 'ThirdPartyNotices.txt'))) { $wrong += 'ThirdPartyNotices.txt가 없습니다. "Build Windows Steam review build" 메뉴로 만든 빌드가 아닙니다.' }
if (Test-Path -LiteralPath (Join-Path $Build 'steam_appid.txt')) { $wrong += 'steam_appid.txt가 있습니다. 시험 빌드에만 들어가는 파일입니다.' }
if (Get-ChildItem -LiteralPath $Build -Directory -Filter '*DoNotShip*') { $wrong += '"DoNotShip" 폴더가 있습니다.' }
$boot = Join-Path $Build 'ChessFight_Data/boot.config'
if ((Test-Path -LiteralPath $boot) -and (Select-String -LiteralPath $boot -Pattern 'player-connection' -Quiet)) { $wrong += '개발 빌드입니다(boot.config에 만든 PC의 주소가 있음).' }
if ($wrong.Count -gt 0) { throw ("올리면 안 되는 폴더입니다: $Build`n  " + ($wrong -join "`n  ")) }

New-Item -ItemType Directory -Path (Join-Path $Out 'output') -Force | Out-Null
$Out = (Resolve-Path -LiteralPath $Out).ProviderPath
if ("$Build$Out" -match '[^\x00-\x7F]') { Write-Warning 'steamcmd는 한글이 든 경로를 못 읽을 수 있습니다. 빌드와 이 저장소를 영어 경로로 옮기는 편이 안전합니다.' }
if (!$Description) { $Description = 'review build ' + (Get-Date -Format 'yyyy-MM-dd HH:mm') }
$Description = $Description -replace '"', "'"

# No SetLive: Valve does not let a script put a build on the default branch. That is a click on the app's Builds page.
$script = @"
"AppBuild"
{
	"AppID" "$App"
	"Desc" "$Description"
	"Preview" "$([int][bool]$Preview)"
	"ContentRoot" "$Build"
	"BuildOutput" "$(Join-Path $Out 'output')"
	"Depots"
	{
		"$Depot"
		{
			"FileMapping"
			{
				"LocalPath" "*"
				"DepotPath" "."
				"Recursive" "1"
			}
		}
	}
}
"@
$file = Join-Path $Out "app_build_$App.vdf"
[IO.File]::WriteAllText($file, $script + "`n", (New-Object Text.UTF8Encoding $false))

$files = @(Get-ChildItem -LiteralPath $Build -Recurse -File)
$size = ($files | Measure-Object Length -Sum).Sum / 1e9
Write-Host ("올릴 폴더: {0} (파일 {1}개, {2:0.00} GB)" -f $Build, $files.Count, $size)
Write-Host "만든 스크립트: $file"
Write-Host ''
Write-Host '아직 아무것도 올리지 않았습니다. 올리려면 Steamworks SDK의 sdk\tools\ContentBuilder\builder 폴더에서 아래를 실행합니다(비밀번호는 steamcmd가 묻습니다).'
Write-Host "  .\steamcmd.exe +login <빌드 계정> +run_app_build `"$file`" +quit"
