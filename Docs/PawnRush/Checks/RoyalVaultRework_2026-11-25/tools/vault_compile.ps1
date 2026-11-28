param(
    [Parameter(Mandatory=$true)][string]$ProjectRoot,
    [Parameter(Mandatory=$true)][string]$Out,
    [string[]]$ExcludeEditor = @(),
    [ValidateSet('PawnRush','Editor')][string]$Upto = 'Editor',
    [string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor'
)
# A private, faster copy of Tools/Test-NetworkCompile.ps1 for the vault rework: Core, Game, VFX, Gameplay, PawnRush and
# PawnRushEditor only, into its own output folder (so parallel agents do not share Temp/NetworkCompile). -ExcludeEditor
# drops named files (e.g. RoyalVaultBotTest.cs) from the PawnRushEditor assembly while another agent rewrites them.
# The real Tools/Test-NetworkCompile.ps1 is still the final check.
$ErrorActionPreference = 'Stop'
function Get-AssemblySources([string]$AssemblyFolder) {
    foreach ($sourceDirectory in @("$ProjectRoot/Assets/Scripts/$AssemblyFolder", "$ProjectRoot/Assets/Prototype/PawnRush/Scripts/$AssemblyFolder")) {
        if (Test-Path -LiteralPath $sourceDirectory) {
            Get-ChildItem -LiteralPath $sourceDirectory -Recurse -Filter '*.cs' | ForEach-Object FullName
        }
    }
}
New-Item -ItemType Directory -Path $Out -Force | Out-Null
$data = Join-Path $UnityEditor 'Data'
$compilerHost = Join-Path $data 'NetCoreRuntime/dotnet.exe'
$compiler = Join-Path $data 'DotNetSdkRoslyn/csc.dll'
$baseArgs = @('-nologo','-noconfig','-nostdlib+','-target:library','-langversion:latest','-nowarn:CS0618,CS0649,CS0414,CS0169,CS0067')
$standardRefs = Get-ChildItem "$data/NetStandard/ref/2.1.0" -Filter '*.dll' | ForEach-Object { '-r:'+$_.FullName }
$unityRefs = Get-ChildItem "$data/Managed/UnityEngine" -Filter 'UnityEngine*.dll' | ForEach-Object { '-r:'+$_.FullName }
$symbols = '-define:UNITY_EDITOR,UNITY_EDITOR_WIN,UNITY_STANDALONE_WIN,UNITY_STANDALONE,UNITY_2017_1_OR_NEWER'
function Invoke-Csc([string]$Name, [string[]]$CompileArgs) {
    $rsp = Join-Path $Out ($Name + '.rsp')
    [System.IO.File]::WriteAllLines($rsp, [string[]]($CompileArgs | ForEach-Object { '"' + $_ + '"' }), (New-Object System.Text.UTF8Encoding $false))
    & $compilerHost $compiler "@$rsp"
    if ($LASTEXITCODE -ne 0) { throw "$Name compilation failed." }
    Write-Output "OK: $Name"
}
Invoke-Csc 'Core' ($baseArgs + @($standardRefs) + @("-out:$Out/ChessFight.Network.Core.dll") + @(Get-AssemblySources 'Core'))
Invoke-Csc 'Game' ($baseArgs + @($standardRefs) + @($unityRefs) + @($symbols, "-r:$data/Managed/UnityEditor.dll", "-r:$Out/ChessFight.Network.Core.dll", "-out:$Out/ChessFight.Game.dll") + @(Get-AssemblySources 'Game'))
Invoke-Csc 'VFX' ($baseArgs + @($standardRefs) + @($unityRefs) + @($symbols, "-r:$data/Managed/UnityEditor.dll", "-r:$Out/ChessFight.Game.dll", "-r:$Out/ChessFight.Network.Core.dll", "-out:$Out/ChessFight.VFX.dll") + @(Get-AssemblySources 'VFX'))
Invoke-Csc 'Gameplay' ($baseArgs + @($standardRefs) + @($unityRefs) + @($symbols, "-r:$Out/ChessFight.Game.dll", "-r:$Out/ChessFight.Network.Core.dll", "-out:$Out/ChessFight.Gameplay.dll") + @(Get-AssemblySources 'Gameplay'))
Invoke-Csc 'PawnRush' ($baseArgs + @($standardRefs) + @($unityRefs) + @($symbols, "-r:$data/Managed/UnityEditor.dll", "-r:$Out/ChessFight.Game.dll", "-r:$Out/ChessFight.Gameplay.dll", "-r:$Out/ChessFight.Network.Core.dll", "-r:$Out/ChessFight.VFX.dll", "-out:$Out/ChessFight.PawnRush.dll") + @(Get-AssemblySources 'PawnRush'))
if ($Upto -eq 'PawnRush') { Write-Output 'PASS (up to PawnRush)'; return }
$editorSources = @(Get-AssemblySources 'PawnRushEditor') | Where-Object { $ExcludeEditor -notcontains (Split-Path $_ -Leaf) }
Invoke-Csc 'PawnRushEditor' ($baseArgs + @($standardRefs) + @($unityRefs) + @($symbols, "-r:$data/Managed/UnityEditor.dll", "-r:$Out/ChessFight.PawnRush.dll", "-r:$Out/ChessFight.Gameplay.dll", "-r:$Out/ChessFight.Game.dll", "-r:$Out/ChessFight.Network.Core.dll", "-out:$Out/ChessFight.PawnRush.Editor.dll") + @($editorSources))
Write-Output ('PASS (up to PawnRushEditor; excluded: ' + ($ExcludeEditor -join ', ') + ')')
