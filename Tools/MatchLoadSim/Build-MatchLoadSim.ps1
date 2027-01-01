# Builds the matchmaking load simulation (R1035) with Unity's own C# compiler: the game's Core rules and SteamSession,
# against FakeSteamLoad.cs instead of Steam. Run the result with mono (or straight on Windows' .NET Framework):
#   & Temp/MatchLoadSim/LoadSim.exe release-600 players=600 over=60 out=C:/somewhere/runs.jsonl
# Docs/Network/SESSION.md §15 says what it assumes, how to read it and what it found.
param([string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor', [string]$Output = '')
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$mono = Join-Path $UnityEditor 'Data/MonoBleedingEdge/bin/mono.exe'
$compiler = Join-Path $UnityEditor 'Data/MonoBleedingEdge/lib/mono/4.5/csc.exe'
$output = if ($Output) { $Output } else { Join-Path $projectRoot 'Temp/MatchLoadSim/LoadSim.exe' }
New-Item -ItemType Directory -Path (Split-Path $output -Parent) -Force | Out-Null
$coreDirectories = @((Join-Path $projectRoot 'Assets/Scripts/Core'), (Join-Path $projectRoot 'Assets/Prototype/PawnRush/Scripts/Core'))
$sources = @(Get-ChildItem -LiteralPath $coreDirectories -Recurse -Filter '*.cs' | ForEach-Object FullName)
$sources += Join-Path $projectRoot 'Assets/Scripts/Network/SteamSession.cs'
$sources += Join-Path $projectRoot 'Assets/Scripts/Network/SteamSession.Yard.cs'
$sources += Join-Path $projectRoot 'Assets/Scripts/Network/SteamSession.Again.cs'
$sources += Join-Path $projectRoot 'Assets/Scripts/Network/SteamSession.Leave.cs'
$sources += Join-Path $projectRoot 'Assets/Scripts/Network/SteamSession.Rematch.cs'
$sources += Join-Path $projectRoot 'Assets/Scripts/Network/SteamSession.Answers.cs'
$sources += Join-Path $projectRoot 'Assets/Scripts/Network/SteamSession.Rooms.cs'
$sources += Join-Path $projectRoot 'Assets/Scripts/Network/SteamSession.Distance.cs'
$sources += Join-Path $projectRoot 'Assets/Scripts/Network/SteamRegion.cs'
$sources += Join-Path $PSScriptRoot 'FakeSteamLoad.cs'
$sources += Join-Path $PSScriptRoot 'LoadSim.cs'
& $mono $compiler '-nologo' '-langversion:latest' '-optimize+' '-r:System.Web.Extensions.dll' "-out:$output" @sources
if ($LASTEXITCODE -ne 0) { throw 'Load simulation compilation failed.' }
Write-Output $output
