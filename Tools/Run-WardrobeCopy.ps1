param([string]$Method, [string]$Extra = '', [string]$Results = 'RoyalWardrobeValidation', [string]$Report = 'wardrobe.txt', [int]$Tail = 80)
# The wardrobe's checks on the test copy as it stands (no robocopy: the copy holds work the project does not have yet).
$Copy = 'C:\유니티\ChessFight_TestCopy'
$lock = Join-Path $Copy 'Temp/UnityLockfile'
if (Test-Path -LiteralPath $lock) {
    try { [System.IO.File]::Open($lock, 'Open', 'ReadWrite', 'None').Dispose() }
    catch { throw "A Unity is still open on the copy" }
}
foreach ($f in 'ilpp.pid', 'EditorInstance.json', 'ArtifactDB-lock', 'SourceAssetDB-lock') {
    Remove-Item -LiteralPath (Join-Path $Copy "Library/$f") -ErrorAction SilentlyContinue
}
$log = Join-Path $Copy 'Logs\royalwardrobe_unity.log'
$arguments = @('-batchmode', '-projectPath', "`"$Copy`"", '-executeMethod', "ChessFight.PawnRush.Editor.$Method")
if ($Extra) { $arguments += $Extra.Split(' ') }
$arguments += @('-logFile', "`"$log`"")
$started = Get-Date
$unity = Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' -ArgumentList $arguments -PassThru
$null = $unity.Handle
Write-Output "Unity pid $($unity.Id)"
$unity.WaitForExit()
$file = Join-Path $Copy "Logs/$Results/$Report"
if ((Test-Path -LiteralPath $file) -and (Get-Item -LiteralPath $file).LastWriteTime -ge $started) { Get-Content -LiteralPath $file -Tail $Tail -Encoding UTF8 }
else { Write-Output "No report; Unity's log:"; Get-Content -LiteralPath $log -Tail 80 -Encoding UTF8 }
Write-Output "Unity exit code $($unity.ExitCode), $([int]((Get-Date) - $started).TotalSeconds) s"
