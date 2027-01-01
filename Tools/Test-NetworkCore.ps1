# -Only "R1260": only the tests with that in their name (letters and digits: Korean does not get through to them).
param([string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor', [string]$Only = '')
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
# 2026-12-29: SwordVariant.Trio (the user's Sword Fight skill rework; the only Sword Fight since 2027-01-01) - its own program.
$trioOutput = Join-Path $outputDirectory 'SwordTrioTests.exe'
$trioSources = @($coreSources)
$trioSources += Join-Path $projectRoot 'Tests/Network/SwordTrioTests.cs'
& $mono $compiler '-nologo' '-langversion:latest' "-out:$trioOutput" @trioSources
if ($LASTEXITCODE -ne 0) { throw 'Sword trio test compilation failed.' }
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
# R1223: the public room list.
$sessionSources += Join-Path $projectRoot 'Assets/Scripts/Network/SteamSession.Rooms.cs'
# R1230: how far away an opponent random matching brings (Core MatchReach), and where Steam says this PC is.
$sessionSources += Join-Path $projectRoot 'Assets/Scripts/Network/SteamSession.Distance.cs'
$sessionSources += Join-Path $projectRoot 'Assets/Scripts/Network/SteamRegion.cs'
# R1168: the voice chat over a simulated microphone and network.
$sessionSources += Join-Path $projectRoot 'Assets/Scripts/Network/SteamVoice.cs'
$sessionSources += Join-Path $projectRoot 'Assets/Scripts/Network/SteamRoute.cs'
$sessionSources += Join-Path $projectRoot 'Assets/Scripts/Network/ReceiveErrors.cs'
$sessionSources += Join-Path $projectRoot 'Tests/Network/FakeVoice.cs'
$sessionSources += Join-Path $projectRoot 'Tests/Network/VoiceFlowTests.cs'
$sessionSources += Join-Path $projectRoot 'Tests/Network/FakeSteam.cs'
$sessionSources += Join-Path $projectRoot 'Tests/Network/SessionFlowTests.cs'
$sessionSources += Join-Path $projectRoot 'Tests/Network/MatchFixTests.cs'
$sessionSources += Join-Path $projectRoot 'Tests/Network/RoomListTests.cs'
$sessionSources += Join-Path $projectRoot 'Tests/Network/MatchReachTests.cs'
& $mono $compiler '-nologo' '-langversion:latest' '-r:System.Web.Extensions.dll' "-out:$sessionOutput" @sessionSources
if ($LASTEXITCODE -ne 0) { throw 'Session test compilation failed.' }
# R1260: all of them in pieces, side by side (a program's own "-part=2/4": every fourth test, from the second on), as many at a time
# as the PC has cores to spare: some 4 minutes in place of 12. What each piece says goes to a file of its own.
# R1197: the sessions twice - as they are, and with the matching's fixes switched off, as a player who starts the game with
# -oldMatching has it.
$suites = @(
    @{ Name = 'Core rules'; File = 'core'; Program = $output; Pieces = 5; Arguments = @() },
    @{ Name = 'Sword trio'; File = 'trio'; Program = $trioOutput; Pieces = 1; Arguments = @() },
    @{ Name = 'Sessions'; File = 'session'; Program = $sessionOutput; Pieces = 4; Arguments = @() },
    @{ Name = 'Sessions with -oldMatching'; File = 'session_oldMatching'; Program = $sessionOutput; Pieces = 4; Arguments = @('-oldMatching') })
$waiting = New-Object System.Collections.Queue
foreach ($suite in $suites) {
    $pieces = if ($Only) { 1 } else { $suite.Pieces }
    for ($i = 1; $i -le $pieces; $i++) {
        $arguments = @("`"$($suite.Program)`"") + $suite.Arguments
        if ($pieces -gt 1) { $arguments += "-part=$i/$pieces" }
        if ($Only) { $arguments += "`"-only=$Only`"" }
        $waiting.Enqueue([pscustomobject]@{ Suite = $suite.Name; Piece = "$i/$pieces"; Arguments = $arguments; Process = $null
                                           Log = Join-Path $outputDirectory ('{0}_{1}.txt' -f $suite.File, $i) })
    }
}
$most = [Math]::Max(2, [Environment]::ProcessorCount - 2)
$pieces = @()
while ($waiting.Count -gt 0) {
    if (@($pieces | Where-Object { !$_.Process.HasExited }).Count -ge $most) { Start-Sleep -Milliseconds 200; continue }
    $piece = $waiting.Dequeue()
    $piece.Process = Start-Process -FilePath $mono -ArgumentList $piece.Arguments -RedirectStandardOutput $piece.Log -RedirectStandardError "$($piece.Log).errors" -NoNewWindow -PassThru
    $null = $piece.Process.Handle   # (without it Windows PowerShell never learns the exit code)
    $pieces += $piece
}
$failed = @()
foreach ($piece in $pieces) {
    $piece.Process.WaitForExit()
    if ($piece.Process.ExitCode -eq 0) { continue }
    $failed += "$($piece.Suite) $($piece.Piece)"
    Write-Output "---- $($piece.Suite) $($piece.Piece) failed ($($piece.Log)):"
    Get-Content -LiteralPath $piece.Log, "$($piece.Log).errors" | Where-Object { $_ -notmatch '^PASS ' } | Select-Object -First 30
}
foreach ($suite in $suites) {
    $logs = @($pieces | Where-Object { $_.Suite -eq $suite.Name } | ForEach-Object Log)
    Write-Output ('{0}: {1} passed' -f $suite.Name, @(Select-String -LiteralPath $logs -Pattern '^PASS ').Count)
}
if ($failed) { throw "Tests failed: $($failed -join ', ')" }
