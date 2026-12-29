# Builds the match-latency simulation (Docs/Network/GLOBAL_LATENCY_STUDY.md 5.4) with the .NET 6 that comes with Unity:
# the game's Core rules as they are in this checkout, against modelled lines and frames. Prints the path of the built dll.
param([string]$Name = 'game', [string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor')
$ErrorActionPreference = 'Stop'
$repo = (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent) -replace '\\', '/'
$data = "$UnityEditor/Data"
$runtime = Get-ChildItem "$data/NetCoreRuntime/shared/Microsoft.NETCore.App" -Directory | Select-Object -First 1
$bin = "$repo/Temp/NetSimStudy/$Name"
New-Item -ItemType Directory -Force -Path $bin | Out-Null
$sources = @()
foreach ($d in "$repo/Assets/Scripts/Core", "$repo/Assets/Prototype/PawnRush/Scripts/Core") { $sources += Get-ChildItem -LiteralPath $d -Recurse -Filter '*.cs' | ForEach-Object FullName }
$sources += Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' | ForEach-Object FullName
$lines = @('-nologo', '-langversion:latest', '-optimize+', '-target:exe', '-nowarn:1701,1702,8632,0649,0414,0169', "-out:`"$bin/NetSim.dll`"")
foreach ($dll in Get-ChildItem $runtime.FullName -Filter '*.dll') { try { [void][Reflection.AssemblyName]::GetAssemblyName($dll.FullName); $lines += "-r:`"$($dll.FullName)`"" } catch { } }
$lines += $sources | ForEach-Object { "`"$_`"" }
[IO.File]::WriteAllLines("$bin/build.rsp", [string[]]$lines, (New-Object Text.UTF8Encoding($false)))
& "$data/NetCoreRuntime/dotnet.exe" "$data/DotNetSdkRoslyn/csc.dll" "@$bin/build.rsp"
if ($LASTEXITCODE -ne 0) { throw 'The latency simulation did not compile.' }
[IO.File]::WriteAllText("$bin/NetSim.runtimeconfig.json", "{`"runtimeOptions`":{`"tfm`":`"net6.0`",`"framework`":{`"name`":`"Microsoft.NETCore.App`",`"version`":`"$($runtime.Name)`"},`"configProperties`":{`"System.GC.Concurrent`":false,`"System.GC.Server`":false,`"System.Runtime.TieredPGO`":true,`"System.Globalization.Invariant`":true}}}")
Write-Output "$bin/NetSim.dll"
