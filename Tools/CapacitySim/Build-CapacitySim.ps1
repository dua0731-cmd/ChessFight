# Builds the capacity simulation (Docs/Network/CAPACITY_STUDY.md) with the .NET 6 that comes with Unity: the game's Core
# rules and SteamSession as they are, against SteamWorld.cs instead of Steam. Prints the path of the built dll.
#   -Improved   the study's own laboratory: the game as it was when it was studied ($Studied, out of git) with improve.patch
#               (switches in Improve.cs, all off by default), on a copy under Temp/CapacitySim. What the study advised is in the
#               game since R1197 (Core MatchFixes: fixes=0 or fixes=1 on a run's line), so the patch no longer fits today's files.
param([switch]$Improved, [string]$Name = '', [string]$Studied = '1d0063198', [string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor')
$ErrorActionPreference = 'Stop'
$repo = (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent) -replace '\\', '/'
$data = "$UnityEditor/Data"
$dotnet = "$data/NetCoreRuntime/dotnet.exe"
$csc = "$data/DotNetSdkRoslyn/csc.dll"
$runtime = Get-ChildItem "$data/NetCoreRuntime/shared/Microsoft.NETCore.App" -Directory | Select-Object -First 1
if (-not $Name) { $Name = if ($Improved) { 'improved' } else { 'game' } }
$temp = "$repo/Temp/CapacitySim"; $bin = "$temp/$Name"
New-Item -ItemType Directory -Force -Path $bin | Out-Null
$sources = @(); $game = $repo
if ($Improved)
{
    # Temp/CapacitySim/studied: the rules, the session and its tests of that commit (Test-Improve.ps1 plays them).
    $game = "$temp/studied"
    if (-not (Test-Path "$game/$Studied.txt"))
    {
        if (Test-Path $game) { Remove-Item -Recurse -Force -LiteralPath $game }
        New-Item -ItemType Directory -Force -Path $game | Out-Null
        & git -C $repo archive --format=zip -o "$temp/studied.zip" $Studied Assets/Scripts/Core Assets/Prototype/PawnRush/Scripts/Core Assets/Scripts/Network Assets/Resources/Localization/Strings.txt Tests/Network
        if ($LASTEXITCODE -ne 0) { throw "The studied commit $Studied is not in this clone (a shallow one? git fetch --unshallow)." }
        Expand-Archive -LiteralPath "$temp/studied.zip" -DestinationPath $game; Remove-Item -LiteralPath "$temp/studied.zip"
        Set-Content -LiteralPath "$game/$Studied.txt" 'whole'
    }
}
foreach ($d in "$game/Assets/Scripts/Core", "$game/Assets/Prototype/PawnRush/Scripts/Core") { $sources += Get-ChildItem -LiteralPath $d -Recurse -Filter '*.cs' | ForEach-Object FullName }
$session = "$game/Assets/Scripts/Network"
if ($Improved)
{
    # The patch was made against LF files: the copy is written with LF, whatever the checkout has.
    # Emptied first: another commit's session may have had more files.
    $copy = "$temp/session"; if (Test-Path $copy) { Remove-Item -Recurse -Force -LiteralPath $copy }
    New-Item -ItemType Directory -Force -Path $copy | Out-Null
    $utf8 = New-Object Text.UTF8Encoding($false)
    foreach ($f in Get-ChildItem -LiteralPath $session -Filter 'SteamSession*.cs') { [IO.File]::WriteAllText("$copy/$($f.Name)", [IO.File]::ReadAllText($f.FullName).Replace("`r`n", "`n"), $utf8) }
    [IO.File]::WriteAllText("$copy/improve.patch", [IO.File]::ReadAllText("$PSScriptRoot/improve.patch").Replace("`r`n", "`n"), $utf8)
    # Outside the repository's own work tree as far as git is concerned (GIT_DIR away), or it would skip files that are ignored.
    Push-Location $copy
    try { $env:GIT_CEILING_DIRECTORIES = $temp; & git apply --unsafe-paths improve.patch; if ($LASTEXITCODE -ne 0) { throw "improve.patch does not fit the session of $Studied" } }
    finally { Remove-Item Env:GIT_CEILING_DIRECTORIES -ErrorAction SilentlyContinue; Pop-Location }
    $session = $copy
    $sources += "$PSScriptRoot/Improve.cs"
}
$sources += Get-ChildItem -LiteralPath $session -Filter 'SteamSession*.cs' | ForEach-Object FullName
if (-not $Improved) { $sources += "$session/SteamRegion.cs" }   # (R1230; the studied game had none)
$sources += "$PSScriptRoot/SteamWorld.cs", "$PSScriptRoot/World.cs", "$PSScriptRoot/CrowdSim.cs"
$lines = @('-nologo', '-langversion:latest', '-optimize+', '-target:exe', '-nowarn:1701,1702,8632,0649,0414,0169', "-out:`"$bin/CrowdSim.dll`"")
foreach ($dll in Get-ChildItem $runtime.FullName -Filter '*.dll') { try { [void][Reflection.AssemblyName]::GetAssemblyName($dll.FullName); $lines += "-r:`"$($dll.FullName)`"" } catch { } }
$lines += $sources | ForEach-Object { "`"$_`"" }
[IO.File]::WriteAllLines("$bin/build.rsp", [string[]]$lines, (New-Object Text.UTF8Encoding($false)))
& $dotnet $csc "@$bin/build.rsp"
if ($LASTEXITCODE -ne 0) { throw 'The capacity simulation did not compile.' }
[IO.File]::WriteAllText("$bin/CrowdSim.runtimeconfig.json", "{`"runtimeOptions`":{`"tfm`":`"net6.0`",`"framework`":{`"name`":`"Microsoft.NETCore.App`",`"version`":`"$($runtime.Name)`"},`"configProperties`":{`"System.GC.Concurrent`":false,`"System.GC.Server`":false,`"System.Runtime.TieredPGO`":true,`"System.Globalization.Invariant`":true}}}")
Write-Output "$bin/CrowdSim.dll"
