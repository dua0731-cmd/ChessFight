# Runs a list of matches through the network simulation, before and after running on (R1228), and prints a table (README.md).
#   powershell -ExecutionPolicy Bypass -File Tools/NetSim/Run-NetSim.ps1                      runs/runon.txt, 100 matches a line
#   powershell -ExecutionPolicy Bypass -File Tools/NetSim/Run-NetSim.ps1 -List my.txt -Seeds 40 -Csv out.csv
#   powershell -ExecutionPolicy Bypass -File Tools/NetSim/Run-NetSim.ps1 -List legs           what its lines are like (or: motion)
# Built each time with the .NET 6 that comes with Unity, from the game's own Core files. Exit code 2: something came out worse.
param([string]$List = "$PSScriptRoot/runs/runon.txt", [int]$Seeds = 100, [int]$From = 0, [string]$Csv = '',
      [string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor')
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8
$repo = (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent) -replace '\\', '/'
$data = "$UnityEditor/Data"
$dotnet = "$data/NetCoreRuntime/dotnet.exe"
$csc = "$data/DotNetSdkRoslyn/csc.dll"
$runtime = Get-ChildItem "$data/NetCoreRuntime/shared/Microsoft.NETCore.App" -Directory | Select-Object -First 1
$bin = "$repo/Temp/NetSim"
New-Item -ItemType Directory -Force -Path $bin | Out-Null
$lines = @('-nologo', '-langversion:latest', '-optimize+', '-target:exe', '-nowarn:1701,1702,8632,0649,0414,0169', "-out:`"$bin/NetSim.dll`"")
foreach ($dll in Get-ChildItem $runtime.FullName -Filter '*.dll') { try { [void][Reflection.AssemblyName]::GetAssemblyName($dll.FullName); $lines += "-r:`"$($dll.FullName)`"" } catch { } }
foreach ($d in "$repo/Assets/Scripts/Core", "$repo/Assets/Prototype/PawnRush/Scripts/Core", $PSScriptRoot) { $lines += Get-ChildItem -LiteralPath $d -Recurse -Filter '*.cs' | ForEach-Object { "`"$($_.FullName)`"" } }
[IO.File]::WriteAllLines("$bin/build.rsp", [string[]]$lines, (New-Object Text.UTF8Encoding($false)))
& $dotnet $csc "@$bin/build.rsp"
if ($LASTEXITCODE -ne 0) { throw 'The network simulation did not compile.' }
[IO.File]::WriteAllText("$bin/NetSim.runtimeconfig.json", "{`"runtimeOptions`":{`"framework`":{`"name`":`"Microsoft.NETCore.App`",`"version`":`"$($runtime.Name)`"},`"configProperties`":{`"System.Globalization.Invariant`":true}}}")
$run = @($List)
if ($List -ne 'legs' -and $List -ne 'motion')
{
    $run = @((Resolve-Path -LiteralPath $List).Path, "seeds=$Seeds", "from=$From")
    if ($Csv) { $run += "out=$Csv" }
}
& $dotnet "$bin/NetSim.dll" @run
exit $LASTEXITCODE
