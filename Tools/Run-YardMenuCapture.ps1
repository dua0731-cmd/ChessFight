# R918: pictures of the practice yard's Esc menu (파티와 나가기 on / off for a party leader, none for a member) on the
# project copy. The menu is IMGUI, which batch mode never draws, so this one starts a WINDOWED Unity on the copy (a window
# shows for a minute or two and closes by itself); the open Editor on this project is left alone.
# Results: <copy>/Logs/YardMenuCapture (1_leader_party_on.png, 2_leader_party_off.png, 3_member.png, yard_menu.txt).
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$Copy = 'C:\유니티\ChessFight_TestCopy'
$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor'
$skipDirs = @('.git', 'Temp', 'Logs', 'obj', '.vs', '.vscode', 'Library', 'UserSettings')
$skipFiles = @('*.csproj', '*.sln', '*.slnx', '*.blend', '*.blend1')
Write-Host "Bringing the copy up to date: $Copy"
robocopy $root $Copy /MIR /XD @skipDirs /XF @skipFiles /R:1 /W:1 /MT:16 /NP /NFL /NDL | Out-Null
if ($LASTEXITCODE -ge 8) { throw "robocopy failed ($LASTEXITCODE)" }
foreach ($f in 'ilpp.pid', 'EditorInstance.json', 'ArtifactDB-lock', 'SourceAssetDB-lock') {
    Remove-Item -LiteralPath (Join-Path $Copy "Library/$f") -ErrorAction SilentlyContinue
}
Remove-Item -LiteralPath (Join-Path $Copy 'Temp/UnityLockfile') -ErrorAction SilentlyContinue
$logs = Join-Path $Copy 'Logs'
New-Item -ItemType Directory -Path $logs -Force | Out-Null
Remove-Item -LiteralPath (Join-Path $logs 'YardMenuCapture') -Recurse -ErrorAction SilentlyContinue
$unityLog = Join-Path $logs 'yard_menu_capture_unity.log'
$arguments = @('-projectPath', "`"$Copy`"", '-executeMethod', 'ChessFight.PawnRush.Editor.YardMenuCapture.Run', '-logFile', "`"$unityLog`"")
Write-Host 'Capturing the yard menu in a windowed Unity (Play, Game view)...'
$unity = Start-Process -FilePath (Join-Path $UnityEditor 'Unity.exe') -ArgumentList $arguments -PassThru
if (!$unity.WaitForExit(600000)) { Stop-Process -Id $unity.Id -Force; throw 'the windowed Unity did not finish in 10 minutes' }
Write-Host "Unity exit code $($unity.ExitCode)"
Get-Content -LiteralPath (Join-Path $logs 'YardMenuCapture/yard_menu.txt') -ErrorAction SilentlyContinue
exit $unity.ExitCode
