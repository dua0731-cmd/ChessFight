# Tries a new TU_Map.fbx in a test copy of the project, on a PC with Unity: pictures in Play before and after from the same
# places (tu_yard_shots.cs), then the practice yard's and the tutorial's checks with the new model. At the end the copy has its
# own model again and the picture script is gone. The copy is used as it stands: nothing is fetched, mirrored or committed.
#   powershell -ExecutionPolicy Bypass -File tu_map_try.ps1 -New <TU_Map.fbx> [-Copy C:\cf-aitxma\unity] [-Steps before,after,yard,tutorial]
# Results in <copy>/Logs: YardShots/*.jpg, PracticeYardValidation/yard.txt, TutorialValidation/tutorial.txt, tu_map_<step>.log
param(
    [Parameter(Mandatory = $true)][string]$New,
    [string]$Copy = 'C:\cf-aitxma\unity',
    [string[]]$Steps = @('before', 'after', 'yard', 'tutorial'),
    [string]$Unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe'
)
$ErrorActionPreference = 'Stop'
$Steps = @($Steps | ForEach-Object { $_ -split ',' })                             # -File hands a list over as one string
$New = (Resolve-Path -LiteralPath $New).Path
$model = Join-Path $Copy 'Assets\Art\Tutorial\Models\TU_Map.fbx'
$helper = Join-Path $Copy 'Assets\Scripts\RagdollLabEditor\YardShots.cs'
$kept = Join-Path (Split-Path $New) 'TU_Map_of_the_copy.fbx'
$logs = Join-Path $Copy 'Logs'
$lock = Join-Path $Copy 'Temp\UnityLockfile'
if (Test-Path -LiteralPath $lock) {
    try { [System.IO.File]::Open($lock, 'Open', 'ReadWrite', 'None').Dispose() }
    catch { throw "A Unity is open on the copy ($lock is locked): wait until it is done." }
}
if ((Get-Item -LiteralPath $model).Length -lt 1000000) { throw "$model is not the real file (a Git LFS pointer?)" }
New-Item -ItemType Directory -Path $logs -Force | Out-Null
$own = (Get-FileHash -LiteralPath $model).Hash
Copy-Item -LiteralPath $model -Destination $kept -Force

function Invoke-Step([string]$name, [string]$method, [string[]]$more) {
    if ($Steps -notcontains $name) { return }
    $log = Join-Path $logs "tu_map_$name.log"
    $arguments = @('-batchmode', '-projectPath', "`"$Copy`"", '-executeMethod', "ChessFight.RagdollLab.Editor.$method.RunBatch") + $more + @('-logFile', "`"$log`"")
    $started = Get-Date
    Write-Host ("{0:HH:mm:ss} {1} ..." -f $started, $name)
    $run = Start-Process -FilePath $Unity -ArgumentList $arguments -Wait -PassThru
    Write-Host ("{0:HH:mm:ss} {1}: exit code {2}, {3:n0} s, log {4}" -f (Get-Date), $name, $run.ExitCode, ((Get-Date) - $started).TotalSeconds, $log)
}

try {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'tu_yard_shots.cs') -Destination $helper -Force
    Invoke-Step 'before' 'YardShots' @('-yardShots', 'before')
    Copy-Item -LiteralPath $New -Destination $model -Force
    Invoke-Step 'after' 'YardShots' @('-yardShots', 'after')
    Remove-Item -LiteralPath $helper, "$helper.meta" -Force -ErrorAction SilentlyContinue      # the checks run on the project's own code
    Invoke-Step 'yard' 'PracticeYardValidation' @()
    Invoke-Step 'tutorial' 'TutorialValidation' @()
} finally {
    Remove-Item -LiteralPath $helper, "$helper.meta" -Force -ErrorAction SilentlyContinue
    Copy-Item -LiteralPath $kept -Destination $model -Force
    if ((Get-FileHash -LiteralPath $model).Hash -eq $own) { Write-Host 'The copy has its own TU_Map.fbx again.' }
    else { Write-Warning "THE COPY'S OWN TU_Map.fbx IS NOT BACK: it is kept as $kept" }
}
