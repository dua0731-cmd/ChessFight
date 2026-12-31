param([string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor')
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path $PSScriptRoot -Parent
$mono = Join-Path $UnityEditor 'Data/MonoBleedingEdge/bin/mono.exe'
$compiler = Join-Path $UnityEditor 'Data/MonoBleedingEdge/lib/mono/4.5/csc.exe'
$outputDirectory = Join-Path $projectRoot 'Temp/NetworkTests'
New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
$output = Join-Path $outputDirectory 'NetworkCoreTests.exe'
# Archived rules keep the original Core assembly through an asmref in Unity.
$coreDirectories = @((Join-Path $projectRoot 'Assets/Scripts/Core'), (Join-Path $projectRoot 'Assets/Prototype/PawnRush/Scripts/Core'))
$coreSources = @(Get-ChildItem -LiteralPath $coreDirectories -Recurse -Filter '*.cs' | ForEach-Object FullName)
$sources = @($coreSources)
$sources += Join-Path $projectRoot 'Tests/Network/NetworkCoreTests.cs'
& $mono $compiler '-nologo' '-langversion:latest' "-out:$output" @sources
if ($LASTEXITCODE -ne 0) { throw 'Core test compilation failed.' }
& $mono $output
if ($LASTEXITCODE -ne 0) { throw 'Core tests failed.' }
# 2026-12-29: SwordVariant.Trio (the user's Sword Fight skill rework) - its own program, so it merges without touching NetworkCoreTests.cs.
$trioOutput = Join-Path $outputDirectory 'SwordTrioTests.exe'
$trioSources = @($coreSources)
$trioSources += Join-Path $projectRoot 'Tests/Network/SwordTrioTests.cs'
& $mono $compiler '-nologo' '-langversion:latest' "-out:$trioOutput" @trioSources
if ($LASTEXITCODE -ne 0) { throw 'Sword trio test compilation failed.' }
& $mono $trioOutput
if ($LASTEXITCODE -ne 0) { throw 'Sword trio tests failed.' }
$sessionOutput = Join-Path $outputDirectory 'SessionFlowTests.exe'
$sessionSources = @($coreSources)
$sessionSources += Join-Path $projectRoot 'Assets/Scripts/Network/SteamSession.cs'
# R918: the practice yard's own room (the waiting room), a part of the same class.
$sessionSources += Join-Path $projectRoot 'Assets/Scripts/Network/SteamSession.Yard.cs'
# R1048: a room a player made opening again after its match, a part of the same class.
$sessionSources += Join-Path $projectRoot 'Assets/Scripts/Network/SteamSession.Again.cs'
# R1150: a cancel that crosses the start.
$sessionSources += Join-Path $projectRoot 'Assets/Scripts/Network/SteamSession.Leave.cs'
# R1157: the result's rematch button.
$sessionSources += Join-Path $projectRoot 'Assets/Scripts/Network/SteamSession.Rematch.cs'
# R1197: Steam's answers in Player.log and what the matching makes of them (Core MatchFixes).
$sessionSources += Join-Path $projectRoot 'Assets/Scripts/Network/SteamSession.Answers.cs'
# R1168: the voice chat over a simulated microphone and network.
$sessionSources += Join-Path $projectRoot 'Assets/Scripts/Network/SteamVoice.cs'
$sessionSources += Join-Path $projectRoot 'Assets/Scripts/Network/SteamRoute.cs'
$sessionSources += Join-Path $projectRoot 'Assets/Scripts/Network/ReceiveErrors.cs'
$sessionSources += Join-Path $projectRoot 'Tests/Network/FakeVoice.cs'
$sessionSources += Join-Path $projectRoot 'Tests/Network/VoiceFlowTests.cs'
$sessionSources += Join-Path $projectRoot 'Tests/Network/FakeSteam.cs'
$sessionSources += Join-Path $projectRoot 'Tests/Network/SessionFlowTests.cs'
$sessionSources += Join-Path $projectRoot 'Tests/Network/MatchFixTests.cs'
& $mono $compiler '-nologo' '-langversion:latest' '-r:System.Web.Extensions.dll' "-out:$sessionOutput" @sessionSources
if ($LASTEXITCODE -ne 0) { throw 'Session test compilation failed.' }
# R1197: twice at the same time - as they are, and with the matching's fixes switched off, as a player who starts the game with
# -oldMatching has it (its lines go to a file).
$oldLog = Join-Path $outputDirectory 'SessionFlowTests_oldMatching.txt'
$oldMatching = Start-Process -FilePath $mono -ArgumentList "`"$sessionOutput`" -oldMatching" -RedirectStandardOutput $oldLog -NoNewWindow -PassThru
$null = $oldMatching.Handle   # (without it Windows PowerShell never learns the exit code)
& $mono $sessionOutput
$sessionFailed = $LASTEXITCODE -ne 0
$oldMatching.WaitForExit()
if ($sessionFailed) { throw 'Session tests failed.' }
if ($oldMatching.ExitCode -ne 0) { Get-Content -LiteralPath $oldLog -Tail 12; throw "Session tests failed with -oldMatching: $oldLog" }
Write-Output ('With -oldMatching: {0} passed' -f @(Select-String -LiteralPath $oldLog -Pattern '^PASS ').Count)
